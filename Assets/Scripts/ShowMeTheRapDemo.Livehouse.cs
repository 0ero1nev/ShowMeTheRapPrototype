using System;
using System.Collections.Generic;
using UnityEngine;

public enum LivehouseUpgradeType
{
    Stage,
    Lighting,
    PosterWall,
    Bar,
    AudienceArea
}

public enum LivehouseUpgradeFailure
{
    None,
    MaxLevel,
    NotEnoughCash,
    NotEnoughFans,
    StoryLocked
}

public struct LivehouseAudienceMix
{
    public int support;
    public int neutral;
    public int hater;

    public LivehouseAudienceMix(int supportPercent, int neutralPercent,
        int haterPercent)
    {
        support = supportPercent;
        neutral = neutralPercent;
        hater = haterPercent;
    }
}

public static class LivehouseAudienceReactionSystem
{
    public static LivehouseAudienceMix MixForFame(int fame)
    {
        fame = Mathf.Max(0, fame);
        if (fame < 20) return new LivehouseAudienceMix(10, 25, 65);
        if (fame < 100) return new LivehouseAudienceMix(25, 45, 30);
        if (fame < 500) return new LivehouseAudienceMix(45, 35, 20);
        if (fame < 2000) return new LivehouseAudienceMix(70, 20, 10);
        if (fame < 5000) return new LivehouseAudienceMix(65, 20, 15);
        return new LivehouseAudienceMix(58, 18, 24);
    }

    public static float CommentInterval(int fame)
    {
        if (fame >= 5000) return 2.7f;
        if (fame >= 1000) return 3.3f;
        if (fame >= 100) return 4.2f;
        if (fame >= 20) return 5.2f;
        return 6.8f;
    }

    public static float CommentInterval(int fame, float hype)
    {
        var intensity = Mathf.Abs(Mathf.Clamp(hype, 0f, 100f) - 50f) /
                        50f;
        return CommentInterval(fame) * Mathf.Lerp(1f, .72f, intensity);
    }

    public static LivehouseAudienceMix MixForFameAndHype(int fame,
        float hype)
    {
        var baseMix = MixForFame(fame);
        var shift = Mathf.RoundToInt((Mathf.Clamp(hype, 0f, 100f) - 50f) *
                                     .8f);
        var support = Mathf.Clamp(baseMix.support + shift, 5, 90);
        var hater = Mathf.Clamp(baseMix.hater - shift, 5, 90);
        var neutral = Mathf.Max(5, 100 - support - hater);
        var overflow = support + neutral + hater - 100;
        if (overflow > 0)
        {
            if (support >= hater) support -= overflow;
            else hater -= overflow;
        }
        return new LivehouseAudienceMix(support, neutral, hater);
    }

    public static bool IsPoorPerformance(int perfectCount, int goodCount,
        int missCount)
    {
        var hits = Mathf.Max(0, perfectCount) + Mathf.Max(0, goodCount);
        var misses = Mathf.Max(0, missCount);
        var resolved = hits + misses;
        return misses >= 3 &&
               (misses >= 6 || resolved > 0 && misses * 100 >= resolved * 35);
    }
}

[Serializable]
public sealed class LivehouseData
{
    public int stageLevel;
    public int lightingLevel;
    public int posterWallLevel;
    public int barLevel;
    public int audienceAreaLevel;

    public LivehouseData Clone()
    {
        return new LivehouseData
        {
            stageLevel = Mathf.Clamp(stageLevel, 0, 3),
            lightingLevel = Mathf.Clamp(lightingLevel, 0, 3),
            posterWallLevel = Mathf.Clamp(posterWallLevel, 0, 3),
            barLevel = Mathf.Clamp(barLevel, 0, 3),
            audienceAreaLevel = Mathf.Clamp(audienceAreaLevel, 0, 3)
        };
    }

    public int Level(LivehouseUpgradeType type)
    {
        switch (type)
        {
            case LivehouseUpgradeType.Stage: return stageLevel;
            case LivehouseUpgradeType.Lighting: return lightingLevel;
            case LivehouseUpgradeType.PosterWall: return posterWallLevel;
            case LivehouseUpgradeType.Bar: return barLevel;
            default: return audienceAreaLevel;
        }
    }

    public void SetLevel(LivehouseUpgradeType type, int level)
    {
        level = Mathf.Clamp(level, 0, 3);
        switch (type)
        {
            case LivehouseUpgradeType.Stage:
                stageLevel = level;
                break;
            case LivehouseUpgradeType.Lighting:
                lightingLevel = level;
                break;
            case LivehouseUpgradeType.PosterWall:
                posterWallLevel = level;
                break;
            case LivehouseUpgradeType.Bar:
                barLevel = level;
                break;
            default:
                audienceAreaLevel = level;
                break;
        }
    }
}

public static class LivehouseUpgradeManager
{
    public const int CurrentMaxLevel = 1;
    private static readonly int[] StageCosts = { 500, 2000, 10000 };
    private static readonly int[] LightingCosts = { 300, 1500, 5000 };
    private static readonly int[] PosterCosts = { 200, 1000, 5000 };

    public static int Cost(LivehouseUpgradeType type, int currentLevel)
    {
        if (currentLevel < 0 || currentLevel >= CurrentMaxLevel) return 0;
        switch (type)
        {
            case LivehouseUpgradeType.Stage: return StageCosts[currentLevel];
            case LivehouseUpgradeType.Lighting:
                return LightingCosts[currentLevel];
            case LivehouseUpgradeType.PosterWall:
                return PosterCosts[currentLevel];
            default: return 0;
        }
    }

    public static int FanRequirement(LivehouseUpgradeType type,
        int targetLevel)
    {
        if (type != LivehouseUpgradeType.Stage) return 0;
        if (targetLevel >= 3) return 5000;
        return targetLevel >= 2 ? 200 : 0;
    }

    public static bool StoryRequired(LivehouseUpgradeType type,
        int targetLevel)
    {
        return type == LivehouseUpgradeType.Stage && targetLevel >= 3;
    }

    public static bool BuyUpgrade(LivehouseUpgradeType type,
        LivehouseData data, ref int cash, int fans, bool storyUnlocked,
        out LivehouseUpgradeFailure failure)
    {
        failure = LivehouseUpgradeFailure.None;
        if (data == null)
        {
            failure = LivehouseUpgradeFailure.MaxLevel;
            return false;
        }
        var level = data.Level(type);
        if (level >= CurrentMaxLevel || Cost(type, level) <= 0)
        {
            failure = LivehouseUpgradeFailure.MaxLevel;
            return false;
        }
        var targetLevel = level + 1;
        var cost = Cost(type, level);
        if (cash < cost)
        {
            failure = LivehouseUpgradeFailure.NotEnoughCash;
            return false;
        }
        if (fans < FanRequirement(type, targetLevel))
        {
            failure = LivehouseUpgradeFailure.NotEnoughFans;
            return false;
        }
        if (StoryRequired(type, targetLevel) && !storyUnlocked)
        {
            failure = LivehouseUpgradeFailure.StoryLocked;
            return false;
        }

        cash -= cost;
        data.SetLevel(type, targetLevel);
        return true;
    }

    public static int PerformanceIncome(int stageLevel)
    {
        switch (Mathf.Clamp(stageLevel, 0, 3))
        {
            case 1: return 110;
            case 2: return 160;
            case 3: return 240;
            default: return 100;
        }
    }
}

public sealed partial class ShowMeTheRapDemo
{
    private enum LivehouseCrowdVoice
    {
        Support,
        Neutral,
        Hater
    }

    private sealed class LivehouseCrowdComment
    {
        public string text;
        public int audienceIndex;
        public Vector2 offset;
    }

    private static bool LivehouseEnabled => true;
#if UNITY_EDITOR
    private bool LivehouseLauncherVisible => true;
#else
    private bool LivehouseLauncherVisible => livehouseInviteUnlocked &&
                                             !livehouseInviteUnread;
#endif

    private const string LivehouseBackgroundResource =
        "UI/LivehouseBackground";
    private const string LivehouseLauncherIconResource =
        "UI/LivehouseLauncherIcon";
    private const string LivehouseSongPickerForegroundResource =
        "UI/RecordStoreFeaturedShelf";
    private const string LivehousePerformButtonPaperResource =
        "UI/LivehousePerformButtonPaper";
    private const string LivehouseAudienceResource =
        "UI/LivehouseAudienceSpritesV2";
    private const string LivehousePerformerResource =
        "UI/LivehousePerformerFramesV1";
    private const string LivehousePerformerXKey =
        "ShowMeTheRap.Livehouse.PerformerX";
    private const string LivehousePerformerYKey =
        "ShowMeTheRap.Livehouse.PerformerY";
    private const string LivehouseChartResource = "Livehouse/SongChart";
    private const float LivehouseCountdownDuration = 5f;
    private const float LivehouseMinimumPerformanceDuration = 30f;
    private const float LivehouseRhythmPanelX = 22f;
    private static readonly int[] LivehouseAudienceVariantOrder =
        { 2, 3, 0, 1, 4, 5, 6, 7 };
    private static readonly Vector2[] LivehouseAudienceLayout =
    {
        new Vector2(427f, 337f),
        new Vector2(638f, 277f),
        new Vector2(785f, 334f),
        new Vector2(500f, 248f),
        new Vector2(846f, 251f),
        new Vector2(707f, 374f),
        new Vector2(548f, 386f),
        new Vector2(914f, 350f),
        new Vector2(408f, 260f),
        new Vector2(605f, 225f),
        new Vector2(735f, 220f),
        new Vector2(965f, 245f),
        new Vector2(445f, 410f),
        new Vector2(820f, 405f),
        new Vector2(1018f, 340f),
        new Vector2(996f, 414f)
    };
    private static readonly float[] LivehouseAudienceScales =
    {
        1f, .90f, .90f, .78f, .78f, .90f, .90f, .86f,
        .72f, .68f, .68f, .68f, .82f, .82f, .76f, .78f
    };
    private static readonly string[] LivehousePosterResources =
    {
        "Room/Decoration/UserDecor/poster-01-rap-or-die",
        "Room/Decoration/UserDecor/poster-04-bad-ideas-good-music",
        "Room/Decoration/UserDecor/poster-06-underground",
        "Room/Decoration/UserDecor/sticker-01-dripping-smiley",
        "Room/Decoration/UserDecor/sticker-02-rap",
        "Room/Decoration/UserDecor/sticker-07-dripping-heart",
        "Room/Decoration/UserDecor/note-01-dont-quit"
    };
    private static readonly int[] LivehousePosterUnlockLevels =
    {
        1, 1, 1, 1, 2, 3, 2
    };
    private const string LivehousePosterLayoutVersionKey =
        "ShowMeTheRap.Livehouse.PosterLayoutVersion";
    private const int LivehousePosterLayoutVersion = 2;
    private static readonly string[] LivehousePosterXKeys =
    {
        "ShowMeTheRap.Livehouse.Poster1X",
        "ShowMeTheRap.Livehouse.Poster2X",
        "ShowMeTheRap.Livehouse.Poster3X",
        "ShowMeTheRap.Livehouse.Poster4X",
        "ShowMeTheRap.Livehouse.Poster5X",
        "ShowMeTheRap.Livehouse.Poster6X",
        "ShowMeTheRap.Livehouse.Poster7X"
    };
    private static readonly string[] LivehousePosterYKeys =
    {
        "ShowMeTheRap.Livehouse.Poster1Y",
        "ShowMeTheRap.Livehouse.Poster2Y",
        "ShowMeTheRap.Livehouse.Poster3Y",
        "ShowMeTheRap.Livehouse.Poster4Y",
        "ShowMeTheRap.Livehouse.Poster5Y",
        "ShowMeTheRap.Livehouse.Poster6Y",
        "ShowMeTheRap.Livehouse.Poster7Y"
    };
    private static readonly string[] LivehousePosterScaleKeys =
    {
        "ShowMeTheRap.Livehouse.Poster1Scale",
        "ShowMeTheRap.Livehouse.Poster2Scale",
        "ShowMeTheRap.Livehouse.Poster3Scale",
        "ShowMeTheRap.Livehouse.Poster4Scale",
        "ShowMeTheRap.Livehouse.Poster5Scale",
        "ShowMeTheRap.Livehouse.Poster6Scale",
        "ShowMeTheRap.Livehouse.Poster7Scale"
    };

    private bool livehouseSongPickerOpen;
    private bool livehouseInviteUnlocked;
    private bool livehouseInviteUnread;
    private bool livehouseFirstExitDialoguePending;
    private bool livehouseFirstExitDialogueSeen;
    private int livehouseFirstExitDialogueLine;
    private int livehouseFirstExitDialogueRevealLine = -1;
    private float livehouseFirstExitDialogueLineStartedAt;
    private int livehouseFirstExitDialogueLastVisibleCount;
    private bool livehouseActive;
    private bool livehousePerformanceStarted;
    private bool livehousePerformancePaused;
    private bool livehousePerformanceFinished;
    private bool livehouseCountdownActive;
    private float livehouseCountdownEndsAt;
    private string livehouseSelectedSongId = "";
    private string livehouseSongPickerSelectedSongId = "";
    private Vector2 livehouseSongPickerScroll;
    private Texture2D livehouseBackgroundTexture;
    private Texture2D livehouseLauncherIconTexture;
    private Texture2D livehouseSongPickerForegroundTexture;
    private Texture2D livehouseSongPickerVinylTexture;
    private Texture2D livehouseNowStickerTexture;
    private Texture2D livehousePerformButtonTexture;
    private bool livehousePerformButtonTextureOwned;
    private Texture2D livehouseAudienceTexture;
    private Texture2D livehousePerformerTexture;
    private Vector2 livehousePerformerPosition;
    private bool livehousePerformerPositionLoaded;
    private readonly Vector2[] livehouseAudiencePositions =
        new Vector2[16];
    private LivehouseData livehouseData = new LivehouseData();
    private readonly LivehouseLightingController livehouseLightingController =
        new LivehouseLightingController();
    private bool livehouseUpgradeOpen;
    private bool livehouseUpgradeResumeAfterClose;
    private bool livehousePerformanceRewardGranted;
    private int livehouseLastPerformanceIncome;
    private int livehouseLastPerformanceFans;
    private string livehouseUpgradeFeedback = "";
    private readonly Texture2D[] livehousePosterTextures =
        new Texture2D[7];
    private readonly Vector2[] livehousePosterPositions =
        new Vector2[7];
    private readonly float[] livehousePosterScales = new float[7];
    private Vector2 livehousePosterDragStartPointer;
    private Vector2 livehousePosterDragStartPosition;
    private float livehousePosterResizeStartScale;
    private bool livehousePosterPositionsLoaded;
    private bool livehousePosterScalesLoaded;
    private int livehousePosterDraggingIndex = -1;
    private int livehousePosterResizingIndex = -1;
    private AudioSource livehouseAudioSource;
    private AudioSource livehouseFeedbackAudioSource;
    private AudioSource livehouseCrowdAmbienceSource;
    private AudioSource livehouseCrowdCheerSource;
    private AudioClip livehouseHitSfxClip;
    private AudioClip livehouseMissSfxClip;
    private AudioClip livehouseCrowdAmbienceClip;
    private AudioClip livehouseCrowdCheerClip;
    private LivePerformanceManager livehouseGameplay;
    private LivehouseSongChart livehouseChart;
    private float livehousePerformanceElapsed;
    private float livehousePerformanceDuration;
    private float livehouseFeedbackStartedAt = -10f;
    private LivehouseJudgement livehouseFeedbackJudgement;
    private LivehouseDirection livehouseFeedbackDirection;
    private int livehouseFeedbackDirectionMask;
    private float livehouseHype;
    private float livehouseLastHypeDelta;
    private string livehouseHypeMessage = "";
    private float livehouseHypeMessageUntil;
    private readonly List<LivehouseCrowdComment> livehouseCrowdComments =
        new List<LivehouseCrowdComment>();
    private float livehouseNextCrowdCommentAt;
    private int livehouseCrowdCommentSequence;
    private string livehousePendingCrowdReply = "";
    private LivehouseCrowdVoice livehousePendingCrowdReplyVoice;
    private float livehousePendingCrowdReplyAt;
    private int livehouseCrowdMissMilestone;

    private List<MusicFileData> LivehouseSongs()
    {
        EnsureFirstChapterMusicLibrary();
        var releaseOrder = modularRoomController == null ||
                           modularRoomController.CurrentState == null
            ? null
            : modularRoomController.CurrentState.releasedSongIds;
        return StudioReleasedSongsNewestFirst(firstChapterMusicLibrary,
            releaseOrder);
    }

    private void DrawLivehouseLauncher()
    {
        if (!LivehouseEnabled || !LivehouseLauncherVisible) return;

        var blocked = phoneOpen || storeOpen || notebookOpen ||
                      microphoneInspectOpen || cityMapOpen || settingsOpen ||
                      roomPlacementEditMode || dissBattleOpen ||
                      livehouseSongPickerOpen;
        // Keep the venue permanently visible on the right launcher rail. It
        // sits below the record store instead of sharing its hit area.
        var button = new Rect(1098f, 204f, 72f, 76f);
        var hovered = !blocked && button.Contains(Event.current.mousePosition);

        if (livehouseLauncherIconTexture == null)
        {
            livehouseLauncherIconTexture =
                LoadBundledTexture(LivehouseLauncherIconResource);
            if (livehouseLauncherIconTexture != null)
            {
                livehouseLauncherIconTexture.filterMode = FilterMode.Point;
                livehouseLauncherIconTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }

        if (!blocked)
            DrawStudioHomeHotspotGlow(button, beatRose, hovered, .55f, false);

        var iconRect = new Rect(button.x + 8f, button.y, 56f, 56f);
        if (livehouseLauncherIconTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(iconRect, livehouseLauncherIconTexture,
                ScaleMode.ScaleToFit, true);
        }
        else
        {
            DrawLivehouseMicrophoneIcon(iconRect, beatRose);
        }

        if (hovered && studioLampGlowTexture != null)
        {
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .24f);
            GUI.DrawTexture(new Rect(button.center.x - button.width * .85f,
                    button.center.y - button.height * .85f,
                    button.width * 1.7f, button.height * 1.7f),
                studioLampGlowTexture, ScaleMode.StretchToFill, true);
        }
        GUI.color = Color.white;

        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && !blocked;
        if (!blocked) UseHandCursor(button);
        if (UiButton(button, new GUIContent("", SettingsText(
                "LIVEHOUSE｜选择一首已发行作品进行表演。",
                "LIVEHOUSE | Choose a released song to perform.")),
                GUIStyle.none))
        {
            livehouseSongPickerScroll = Vector2.zero;
            livehouseSongPickerOpen = true;
            StopLobbyBgm();
        }
        GUI.enabled = wasEnabled;
        GUI.color = Color.white;
    }

    private void ReadLivehouseInvite()
    {
        if (!livehouseInviteUnread) return;
        livehouseInviteUnread = false;
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        phoneNotificationWasPending = false;
        SaveCareerProgress();
    }

    private void DrawLivehouseInviteContactChat(Rect phone)
    {
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        if (DrawPhoneActionButton(new Rect(contentX, phone.y + 106f,
                92f, 34f), Loc("phone.contact.back")))
        {
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        DrawContactAvatar(new Rect(contentX + 102f, phone.y + 104f,
            54f, 54f), LivehouseContactIndex, true);
        GUI.Label(new Rect(contentX + 166f, phone.y + 103f,
            contentWidth - 166f, 30f),
            PublisherName(LivehouseContactIndex), phoneContactNameStyle);
        GUI.Label(new Rect(contentX + 166f, phone.y + 134f,
            contentWidth - 166f, 24f),
            PublisherRole(LivehouseContactIndex), smallStyle);

        var messagePanel = new Rect(contentX, phone.y + 187f,
            contentWidth, 270f);
        DrawPhoneInsetPanel(messagePanel, new Color(.042f, .026f, .058f),
            false, false);
        var headerStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        GUI.color = beatRose;
        GUI.Label(new Rect(messagePanel.x + 18f, messagePanel.y + 11f,
            messagePanel.width - 36f, 24f),
            SettingsText("新消息", "NEW MESSAGE"), headerStyle);
        var messageStyle = new GUIStyle(smallStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(messagePanel.x + 18f, messagePanel.y + 44f,
            messagePanel.width - 36f, messagePanel.height - 54f),
            SettingsText(
                "哟。\n\n我看了你的对战。\n\n你有点东西。\n\n今晚有个小舞台。\n\n别给自己丢脸。",
                "Yo.\n\nI saw your battle.\n\nYou got something.\n\nThere's a small stage tonight.\n\nDon't embarrass yourself."),
            messageStyle);

        var unlock = new Rect(contentX, phone.y + 474f,
            contentWidth, 82f);
        DrawPhoneInsetPanel(unlock, new Color(.060f, .035f, .070f),
            false, false);
        if (livehouseLauncherIconTexture == null)
        {
            livehouseLauncherIconTexture =
                LoadBundledTexture(LivehouseLauncherIconResource);
            ConfigureBundledTexture(livehouseLauncherIconTexture);
        }
        var icon = new Rect(unlock.x + 11f, unlock.y + 11f, 60f, 60f);
        if (livehouseLauncherIconTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(icon, livehouseLauncherIconTexture,
                ScaleMode.ScaleToFit, true);
        }
        else
            DrawLivehouseMicrophoneIcon(icon, beatRose);
        var unlockStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true
        };
        GUI.color = acid;
        GUI.Label(new Rect(unlock.x + 82f, unlock.y + 11f,
            unlock.width - 94f, 60f),
            SettingsText("已获得地下演出权",
                "UNDERGROUND PERFORMANCE ACCESS UNLOCKED"),
            unlockStyle);
        GUI.color = Color.white;
    }

#if UNITY_EDITOR
    private void OpenLivehouseEditorDebug()
    {
        if (!LivehouseEnabled || livehouseActive) return;
        titleScreenOpen = false;
        livehouseSongPickerScroll = Vector2.zero;
        livehouseSongPickerOpen = true;
        StopLobbyBgm();
        status = SettingsText("LIVEHOUSE 调试入口 · 选择一首已发行作品",
            "LIVEHOUSE DEBUG · CHOOSE A RELEASED SONG");
        Debug.Log("Livehouse debug opened with F10.");
    }
#endif

    private void DrawLivehouseSongPicker()
    {
        GUI.enabled = true;
        if (livehouseBackgroundTexture == null)
        {
            livehouseBackgroundTexture =
                LoadBundledTexture(LivehouseBackgroundResource);
            ConfigureBundledTexture(livehouseBackgroundTexture);
        }
        GUI.color = Color.white;
        if (livehouseBackgroundTexture != null)
            GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f),
                livehouseBackgroundTexture, ScaleMode.ScaleAndCrop);
        else
            GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = new Color(.002f, .001f, .007f, .58f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = new Color(.08f, .01f, .07f, .18f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 165f), whiteTexture);
        GUI.color = new Color(0f, 0f, 0f, .20f);
        GUI.DrawTexture(new Rect(0f, 610f, 1180f, 150f), whiteTexture);
        DrawLivehouseSongPickerDecor();
        GUI.color = Color.white;

        DrawLivehouseSongPickerTitle();
        DrawLivehouseOutlineCrown(new Rect(675f, 35f, 62f, 58f));

        var pickerSubtitle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        pickerSubtitle.normal.textColor = new Color(.72f, .68f, .78f);
        GUI.Label(new Rect(118f, 94f, 560f, 22f),
            "P I C K  A  T R A C K .   M A K E  T H E M  " +
            "R E M E M B E R .", pickerSubtitle);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .72f);
        GUI.DrawTexture(new Rect(116f, 121f, 560f, 2f), whiteTexture);

        var back = new Rect(42f, 684f, 178f, 50f);
        DrawLivehouseSongPickerBackButton(back);
        UseHandCursor(back);
        if (UiButton(back, GUIContent.none, GUIStyle.none))
        {
            livehouseSongPickerOpen = false;
            return;
        }

        var songs = LivehouseSongs();
        var viewport = new Rect(142f, 146f, 902f, 505f);
        if (songs.Count == 0)
        {
            var emptyStyle = new GUIStyle(bodyStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 17,
                wordWrap = true
            };
            emptyStyle.normal.textColor = new Color(.72f, .67f, .78f);
            GUI.Label(new Rect(viewport.x + 80f, viewport.y + 125f,
                viewport.width - 160f, 120f), SettingsText(
                "还没有可以登台的作品。\n先在发布页面发行一首完整歌曲。",
                "NO SONGS ARE READY FOR THE STAGE YET.\nRELEASE A FULL MIX FIRST."),
                emptyStyle);
            return;
        }

        var pickerSelectionExists = false;
        for (var index = 0; index < songs.Count; index++)
        {
            if (songs[index] == null ||
                songs[index].id != livehouseSongPickerSelectedSongId)
                continue;
            pickerSelectionExists = true;
            break;
        }
        if (!pickerSelectionExists)
            livehouseSongPickerSelectedSongId = songs[0].id;

        const float rowHeight = 154f;
        var contentHeight = Mathf.Max(viewport.height,
            songs.Count * rowHeight + 8f);
        livehouseSongPickerScroll = GUI.BeginScrollView(viewport,
            livehouseSongPickerScroll,
            new Rect(0f, 0f, viewport.width - 20f, contentHeight),
            GUIStyle.none, GUI.skin.verticalScrollbar);
        for (var index = 0; index < songs.Count; index++)
            DrawLivehouseSongRow(new Rect(4f, index * rowHeight,
                viewport.width - 34f, rowHeight - 10f), songs[index]);
        GUI.EndScrollView();
        GUI.color = Color.white;
    }

    private void DrawLivehouseSongPickerDecor()
    {
        if (livehouseSongPickerForegroundTexture == null)
        {
            livehouseSongPickerForegroundTexture = LoadBundledTexture(
                LivehouseSongPickerForegroundResource);
            ConfigureBundledTexture(livehouseSongPickerForegroundTexture);
        }
        if (livehouseSongPickerForegroundTexture != null)
        {
            GUI.color = new Color(.42f, .27f, .48f, .74f);
            GUI.DrawTexture(new Rect(472f, 646f, 770f, 308f),
                livehouseSongPickerForegroundTexture,
                ScaleMode.StretchToFill, true);
        }

        var graffiti = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 17,
            fontStyle = FontStyle.BoldAndItalic,
            wordWrap = true
        };
        graffiti.normal.textColor = new Color(1f, .20f, .58f, .58f);
        GUI.color = Color.white;
        GUI.Label(new Rect(1033f, 48f, 128f, 98f),
            "GOOD\nMUSIC\nFINDS\nPEOPLE.", graffiti);
        graffiti.fontSize = 16;
        graffiti.normal.textColor = new Color(.52f, .34f, .64f, .44f);
        GUI.Label(new Rect(5f, 205f, 104f, 120f),
            "BEATS\nPEOPLE\nSTORIES", graffiti);
    }

    private void DrawLivehouseSongPickerTitle()
    {
        var englishStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 36,
            fontStyle = FontStyle.BoldAndItalic,
            clipping = TextClipping.Overflow
        };
        englishStyle.normal.textColor = Color.white;
        DrawLivehouseRoughTitleText(new Rect(116f, 36f, 276f, 58f),
            "LIVEHOUSE", englishStyle, 1.35f);

        var slashStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 29,
            fontStyle = FontStyle.BoldAndItalic
        };
        slashStyle.normal.textColor = new Color(.86f, .84f, .89f);
        DrawLivehouseRoughTitleText(new Rect(384f, 42f, 48f, 48f),
            "//", slashStyle, .75f);

        var subjectStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = UsesEnglishContent() ? 29 : 31,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Overflow
        };
        subjectStyle.normal.textColor = Color.white;
        DrawLivehouseRoughTitleText(new Rect(438f, 38f, 245f, 55f),
            UsesEnglishContent() ? "PICK A TRACK" : "选择表演歌曲",
            subjectStyle, 1.15f);

        GUI.color = new Color(1f, 1f, 1f, .65f);
        GUI.DrawTexture(new Rect(118f, 87f, 246f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(128f, 91f, 205f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawLivehouseRoughTitleText(Rect rect, string text,
        GUIStyle style, float spread)
    {
        var offsets = new[]
        {
            new Vector2(-spread, 0f), new Vector2(spread, 0f),
            new Vector2(0f, -spread), new Vector2(0f, spread),
            Vector2.zero
        };
        GUI.color = Color.white;
        for (var index = 0; index < offsets.Length; index++)
        {
            var offset = offsets[index];
            GUI.Label(new Rect(rect.x + offset.x, rect.y + offset.y,
                rect.width, rect.height), text, style);
        }
    }

    private void DrawLivehouseOutlineCrown(Rect rect)
    {
        var color = new Color(1f, .16f, .52f, .96f);
        var points = new[]
        {
            new Vector2(rect.x + 7f, rect.y + 43f),
            new Vector2(rect.x + 5f, rect.y + 16f),
            new Vector2(rect.x + 20f, rect.y + 31f),
            new Vector2(rect.x + 30f, rect.y + 7f),
            new Vector2(rect.x + 41f, rect.y + 31f),
            new Vector2(rect.x + 56f, rect.y + 14f),
            new Vector2(rect.x + 53f, rect.y + 43f),
            new Vector2(rect.x + 7f, rect.y + 43f)
        };
        for (var index = 0; index < points.Length - 1; index++)
            DrawLivehouseUiLine(points[index], points[index + 1],
                2.5f, color);
        DrawLivehouseUiLine(new Vector2(rect.x + 9f, rect.y + 49f),
            new Vector2(rect.x + 51f, rect.y + 49f), 2.5f, color);
        DrawLivehouseUiLine(new Vector2(rect.x + 13f, rect.y + 53f),
            new Vector2(rect.x + 47f, rect.y + 53f), 1.5f, color);
        var tips = new[] { points[1], points[3], points[5] };
        for (var index = 0; index < tips.Length; index++)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(tips[index].x - 3f,
                tips[index].y - 3f, 6f, 6f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawLivehouseUiLine(Vector2 from, Vector2 to,
        float thickness, Color color)
    {
        var matrix = GUI.matrix;
        var direction = to - from;
        var length = direction.magnitude;
        var angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        GUIUtility.RotateAroundPivot(angle, from);
        GUI.color = color;
        GUI.DrawTexture(new Rect(from.x, from.y - thickness * .5f,
            length, thickness), whiteTexture);
        GUI.matrix = matrix;
        GUI.color = Color.white;
    }

    private Texture2D LivehouseSongPickerVinylTexture()
    {
        if (livehouseSongPickerVinylTexture != null)
            return livehouseSongPickerVinylTexture;
        const int size = 128;
        livehouseSongPickerVinylTexture = new Texture2D(size, size,
            TextureFormat.RGBA32, false)
        {
            name = "Livehouse Song Picker Vinyl",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        var center = (size - 1) * .5f;
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var dx = (x - center) / center;
            var dy = (y - center) / center;
            var radius = Mathf.Sqrt(dx * dx + dy * dy);
            if (radius > 1f)
            {
                pixels[y * size + x] = new Color32(0, 0, 0, 0);
                continue;
            }
            var groove = .5f + .5f * Mathf.Sin(radius * 190f);
            var highlight = Mathf.Clamp01((-.55f * dx - .83f * dy) *
                                           .5f + .5f);
            var value = Mathf.RoundToInt(10f + groove * 12f +
                                         highlight * 13f);
            Color32 color;
            if (radius < .17f)
                color = new Color32(118, 28, 74, 255);
            else if (radius < .23f)
                color = new Color32(38, 24, 42, 255);
            else
                color = new Color32((byte)value, (byte)value,
                    (byte)(value + 5), 255);
            pixels[y * size + x] = color;
        }
        livehouseSongPickerVinylTexture.SetPixels32(pixels);
        livehouseSongPickerVinylTexture.Apply(false, true);
        return livehouseSongPickerVinylTexture;
    }

    private void DrawLivehouseNowSticker(Rect rect)
    {
        var texture = LivehouseNowStickerTexture();
        if (texture == null) return;
        var matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(-5.5f, rect.center);
        GUI.color = new Color(0f, 0f, 0f, .42f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 4f,
            rect.width, rect.height), texture, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
        GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true);

        var style = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 17,
            fontStyle = FontStyle.BoldAndItalic
        };
        style.normal.textColor = new Color(.035f, .008f, .030f);
        GUI.Label(new Rect(rect.x + 1f, rect.y + 1f,
            rect.width, rect.height), "NOW", style);
        GUI.Label(rect, "NOW", style);
        GUI.matrix = matrix;
        GUI.color = Color.white;
    }

    private Texture2D LivehouseNowStickerTexture()
    {
        if (livehouseNowStickerTexture != null)
            return livehouseNowStickerTexture;
        const int width = 192;
        const int height = 64;
        livehouseNowStickerTexture = new Texture2D(width, height,
            TextureFormat.RGBA32, false)
        {
            name = "Livehouse NOW Torn Sticker",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var top = 3 + Mathf.RoundToInt(Mathf.Sin(x * .19f) * 1.4f) +
                      LivehouseStickerHash(x, 5) % 3;
            var bottom = height - 4 +
                         Mathf.RoundToInt(Mathf.Sin(x * .15f + 1.3f) * 1.5f) -
                         LivehouseStickerHash(x, 9) % 3;
            var left = 3 + LivehouseStickerHash(y, 13) % 4;
            var right = width - 4 - LivehouseStickerHash(y, 21) % 4;
            if (y < top || y > bottom || x < left || x > right)
            {
                pixels[y * width + x] = new Color32(0, 0, 0, 0);
                continue;
            }

            var noise = LivehouseStickerHash(x, y) % 25;
            var red = 236 + noise / 3;
            var green = 31 + noise / 4;
            var blue = 105 + noise / 2;
            var scratch = LivehouseStickerHash(x * 7, y * 11) % 113 < 3 ||
                          y % 17 == 0 &&
                          LivehouseStickerHash(x, y) % 9 < 2;
            if (scratch)
            {
                red -= 48;
                green -= 13;
                blue -= 22;
            }
            var edgeDistance = Mathf.Min(Mathf.Min(y - top, bottom - y),
                Mathf.Min(x - left, right - x));
            var alpha = edgeDistance <= 0
                ? 165 + LivehouseStickerHash(x, y) % 70 : 255;
            pixels[y * width + x] = new Color32((byte)red,
                (byte)green, (byte)blue, (byte)alpha);
        }
        livehouseNowStickerTexture.SetPixels32(pixels);
        livehouseNowStickerTexture.Apply(false, true);
        return livehouseNowStickerTexture;
    }

    private static int LivehouseStickerHash(int x, int y)
    {
        unchecked
        {
            var value = x * 73856093 ^ y * 19349663 ^ 83492791;
            value ^= value >> 13;
            value *= 1274126177;
            return value & 0x7fffffff;
        }
    }

    private void DrawLivehouseSongRow(Rect row, MusicFileData song)
    {
        var choose = new Rect(row.xMax - 205f, row.y + 39f, 176f, 67f);
        if (song != null && Event.current.type == EventType.MouseDown &&
            Event.current.button == 0 && row.Contains(Event.current.mousePosition) &&
            !choose.Contains(Event.current.mousePosition))
        {
            livehouseSongPickerSelectedSongId = song.id;
            Event.current.Use();
        }

        var hovered = row.Contains(Event.current.mousePosition);
        var featured = song != null &&
                       song.id == livehouseSongPickerSelectedSongId;
        var accent = featured ? beatRose : beatIce;
        GUI.color = hovered
            ? new Color(.075f, .025f, .065f, .96f)
            : new Color(.010f, .008f, .018f, .91f);
        GUI.DrawTexture(row, whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b,
            hovered || featured ? .86f : .34f);
        if (featured || hovered)
            DrawLivehousePixelFrame(row, featured ? 2f : 1f);
        else
            GUI.DrawTexture(new Rect(row.x + 4f, row.yMax - 2f,
                row.width - 8f, 2f), whiteTexture);

        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(row.x + 63f, row.y + 14f,
            116f, 116f), LivehouseSongPickerVinylTexture(),
            ScaleMode.ScaleToFit, true);
        var cover = new Rect(row.x + 24f, row.y + 14f, 116f, 116f);
        if (!DrawMusicFileAlbumCover(cover, song))
        {
            GUI.color = new Color(.18f, .06f, .24f, .96f);
            GUI.DrawTexture(cover, whiteTexture);
            var missingStyle = new GUIStyle(phoneHeaderStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 34,
                fontStyle = FontStyle.Bold
            };
            missingStyle.normal.textColor = accent;
            GUI.color = Color.white;
            GUI.Label(cover, "♪", missingStyle);
        }
        GUI.color = new Color(.68f, .64f, .72f, .60f);
        DrawLivehousePixelFrame(cover, 1f);
        GUI.color = Color.white;

        // The NOW sticker is pasted over the sleeve, so draw it after the
        // record and cover instead of letting those layers hide it.
        if (featured)
            DrawLivehouseNowSticker(new Rect(row.x - 5f,
                row.y + 4f, 92f, 34f));

        var nameStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 19,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        nameStyle.normal.textColor = Color.white;
        var displayName = string.IsNullOrWhiteSpace(song.displayName)
            ? SettingsText("未命名作品", "UNTITLED") : song.displayName;
        var nameRect = new Rect(row.x + 190f, row.y + 42f,
            row.width - 460f, 34f);
        var nameContent = new GUIContent(displayName, displayName);
        const int minimumNameFontSize = 10;
        while (nameStyle.fontSize > minimumNameFontSize &&
               nameStyle.CalcSize(nameContent).x > nameRect.width)
            nameStyle.fontSize--;
        var fittedDisplayName = MixDesktopShortName(displayName,
            nameRect.width, nameStyle);
        GUI.Label(nameRect, new GUIContent(fittedDisplayName, displayName),
            nameStyle);
        var duration = song.clip == null ? "--:--" :
            TimeSpan.FromSeconds(song.clip.length).ToString(@"mm\:ss");
        var tempo = song.bpm > 0f
            ? $"{Mathf.RoundToInt(song.bpm)} BPM"
            : "-- BPM";
        var metaStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 9,
            fontStyle = FontStyle.Bold
        };
        metaStyle.normal.textColor = new Color(.54f, .52f, .62f);
        GUI.Label(new Rect(row.x + 191f, row.y + 82f,
            row.width - 460f, 22f),
            $"{tempo}  ·  {duration}", metaStyle);

        DrawLivehousePerformButton(choose, accent,
            featured || choose.Contains(Event.current.mousePosition));
        UseHandCursor(choose);
        if (UiButton(choose, new GUIContent("", SettingsText(
                $"选择《{displayName}》并进入 LIVEHOUSE",
                $"PERFORM {displayName} AT THE LIVEHOUSE")), GUIStyle.none))
            EnterLivehouse(song);
        GUI.color = Color.white;
    }

    private void DrawLivehousePerformButton(Rect rect, Color accent,
        bool highlighted)
    {
        if (highlighted && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, .24f);
            GUI.DrawTexture(new Rect(rect.x - 22f, rect.y - 18f,
                rect.width + 44f, rect.height + 36f), studioLampGlowTexture,
                ScaleMode.StretchToFill, true);
        }
        var buttonTexture = LivehousePerformButtonTexture();
        if (!highlighted)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, .20f);
            GUI.DrawTexture(new Rect(rect.x - 2f, rect.y - 2f,
                rect.width + 4f, rect.height + 4f), buttonTexture,
                ScaleMode.StretchToFill, true);
        }
        GUI.color = new Color(0f, 0f, 0f, .40f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), buttonTexture,
            ScaleMode.StretchToFill, true);
        // Keep the generated paper's original white/grey grain visible.
        // The previous full accent multiply flattened it into a solid colour.
        GUI.color = highlighted
            ? new Color(1f, .98f, .99f, 1f)
            : new Color(.76f, .75f, .79f, .94f);
        GUI.DrawTexture(rect, buttonTexture, ScaleMode.StretchToFill, true);
        GUI.color = new Color(accent.r, accent.g, accent.b,
            highlighted ? .18f : .08f);
        GUI.DrawTexture(rect, buttonTexture, ScaleMode.StretchToFill, true);
        GUI.color = new Color(accent.r, accent.g, accent.b,
            highlighted ? 1f : .76f);

        var playStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 25,
            fontStyle = FontStyle.Bold
        };
        playStyle.normal.textColor = highlighted
            ? new Color(.055f, .018f, .050f)
            : new Color(.045f, .070f, .090f);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 13f, rect.y + 3f, 42f,
            rect.height - 6f), "▶", playStyle);

        var english = UsesEnglishContent();
        var labelStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = english ? TextAnchor.MiddleCenter :
                TextAnchor.UpperLeft,
            fontSize = english ? 16 : 21,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        labelStyle.normal.textColor = playStyle.normal.textColor;
        var labelRect = english
            ? new Rect(rect.x + 55f, rect.y + 5f,
                rect.width - 65f, rect.height - 10f)
            : new Rect(rect.x + 67f, rect.y + 10f,
                rect.width - 75f, 30f);
        var labelText = SettingsText("登台", "PERFORM");
        var labelContent = new GUIContent(labelText);
        while (labelStyle.fontSize > 12 &&
               labelStyle.CalcSize(labelContent).x > labelRect.width)
            labelStyle.fontSize--;
        GUI.Label(labelRect, labelContent, labelStyle);
        if (!english)
        {
            var englishStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 8,
                fontStyle = FontStyle.Bold
            };
            englishStyle.normal.textColor = playStyle.normal.textColor;
            GUI.Label(new Rect(rect.x + 68f, rect.y + 40f,
                rect.width - 76f, 17f), "PERFORM", englishStyle);
        }
        GUI.color = Color.white;
    }

    private Texture2D LivehousePerformButtonTexture()
    {
        if (livehousePerformButtonTexture != null)
            return livehousePerformButtonTexture;
        livehousePerformButtonTexture = LoadBundledTexture(
            LivehousePerformButtonPaperResource);
        if (livehousePerformButtonTexture != null)
        {
            ConfigureBundledTexture(livehousePerformButtonTexture);
            livehousePerformButtonTexture.filterMode = FilterMode.Bilinear;
            livehousePerformButtonTextureOwned = false;
            return livehousePerformButtonTexture;
        }

        const int width = 256;
        const int height = 96;
        livehousePerformButtonTexture = new Texture2D(width, height,
            TextureFormat.RGBA32, false)
        {
            name = "Livehouse Torn Perform Button",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        livehousePerformButtonTextureOwned = true;
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var top = 4 + LivehouseStickerHash(x, 101) % 4 +
                      Mathf.RoundToInt(Mathf.Sin(x * .11f) * 1.6f);
            var bottom = height - 5 - LivehouseStickerHash(x, 109) % 4 +
                         Mathf.RoundToInt(Mathf.Sin(x * .09f + .8f) * 1.5f);
            var left = 5 + LivehouseStickerHash(y, 127) % 5;
            var right = width - 6 - LivehouseStickerHash(y, 139) % 5;
            if (x < left || x > right || y < top || y > bottom)
            {
                pixels[y * width + x] = new Color32(0, 0, 0, 0);
                continue;
            }

            var grain = LivehouseStickerHash(x * 3, y * 5) % 38;
            var value = 218 + grain;
            var chipped = LivehouseStickerHash(x * 13, y * 17) % 251 < 3;
            if (chipped) value = 118 + grain;
            var edgeDistance = Mathf.Min(Mathf.Min(x - left, right - x),
                Mathf.Min(y - top, bottom - y));
            var alpha = edgeDistance == 0
                ? 145 + LivehouseStickerHash(x, y) % 90
                : chipped ? 145 : 255;
            pixels[y * width + x] = new Color32((byte)value,
                (byte)value, (byte)value, (byte)alpha);
        }
        livehousePerformButtonTexture.SetPixels32(pixels);
        livehousePerformButtonTexture.Apply(false, true);
        return livehousePerformButtonTexture;
    }

    private void DrawLivehouseSongPickerBackButton(Rect rect)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        GUI.color = hovered
            ? new Color(.055f, .027f, .070f, .98f)
            : new Color(.008f, .006f, .016f, .92f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, hovered ? .92f : .48f);
        DrawLivehousePixelFrame(rect, hovered ? 2f : 1f);
        var arrowStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 25,
            fontStyle = FontStyle.Bold
        };
        arrowStyle.normal.textColor = beatLavender;
        var labelStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 17,
            fontStyle = FontStyle.Bold
        };
        labelStyle.normal.textColor = beatLavender;
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 10f, rect.y, 46f, rect.height),
            "←", arrowStyle);
        GUI.Label(new Rect(rect.x + 62f, rect.y + 7f,
            rect.width - 68f, 25f), SettingsText("返回", "BACK"),
            labelStyle);
        if (!UsesEnglishContent())
        {
            var englishStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 8,
                fontStyle = FontStyle.Bold
            };
            englishStyle.normal.textColor = new Color(.50f, .43f, .62f);
            GUI.Label(new Rect(rect.x + 63f, rect.y + 31f,
                rect.width - 70f, 15f), "BACK", englishStyle);
        }
        GUI.color = Color.white;
    }

    private void EnterLivehouse(MusicFileData song)
    {
        if (!LivehouseEnabled) return;

        if (song == null) return;
        livehouseSelectedSongId = song.id;
        livehouseSongPickerOpen = false;
        livehouseActive = true;
        livehousePerformanceStarted = false;
        livehousePerformancePaused = false;
        livehousePerformanceFinished = false;
        phoneOpen = false;
        storeOpen = false;
        cityMapOpen = false;
        settingsOpen = false;
        StopLobbyBgm();
        if (livehouseAudioSource != null)
            livehouseAudioSource.Stop();
        livehouseGameplay = null;
        livehousePerformanceRewardGranted = false;
        livehouseLastPerformanceIncome = 0;
        livehouseLastPerformanceFans = 0;
        ResetLivehouseCrowdComments();
        status = SettingsText(
            $"已进入 LIVEHOUSE · 先布置场地，准备好后点击开始表演",
            $"LIVEHOUSE READY · UPGRADE THE VENUE OR START THE SET");
    }

    private void StartLivehousePerformance(MusicFileData song)
    {
        if (song == null) return;
        EnsureMusicFileClip(song);
        if (song.clip == null)
        {
            status = SettingsText("歌曲音频暂时无法读取",
                "THE SONG AUDIO COULD NOT BE LOADED");
            livehousePerformanceStarted = false;
            return;
        }

        if (livehouseAudioSource == null)
        {
            livehouseAudioSource = gameObject.AddComponent<AudioSource>();
            livehouseAudioSource.playOnAwake = false;
            livehouseAudioSource.loop = false;
            livehouseAudioSource.spatialBlend = 0f;
            livehouseAudioSource.priority = 12;
        }
        if (beatSource != null) beatSource.Stop();
        if (vocalSource != null) vocalSource.Stop();
        livehouseAudioSource.Stop();
        livehouseAudioSource.clip = song.clip;
        livehouseAudioSource.volume = .94f;
        livehouseAudioSource.pitch = 1f;
        livehouseAudioSource.time = 0f;
        livehousePerformanceElapsed = 0f;
        livehousePerformanceDuration = Mathf.Max(song.clip.length,
            LivehouseMinimumPerformanceDuration);
        livehouseAudioSource.loop = song.clip.length + .05f <
                                    livehousePerformanceDuration;
        EnsureLivehouseGameplay(livehousePerformanceDuration);
        livehouseFeedbackStartedAt = -10f;
        livehouseFeedbackJudgement = LivehouseJudgement.None;
        livehouseHype = 0f;
        livehouseLastHypeDelta = 0f;
        livehouseHypeMessage = SettingsText("人群正在等待",
            "THE CROWD IS WAITING");
        livehouseHypeMessageUntil = 0f;
        EnsureLivehouseCrowdAudio();
        StopLivehouseCrowdAudio();
        livehousePerformanceStarted = true;
        livehousePerformancePaused = false;
        livehousePerformanceFinished = false;
        livehousePerformanceRewardGranted = false;
        livehouseLastPerformanceIncome = 0;
        livehouseLastPerformanceFans = 0;
        livehouseCountdownActive = true;
        livehouseCountdownEndsAt = Time.unscaledTime +
                                    LivehouseCountdownDuration;
        ResetLivehouseCrowdComments();
        livehouseNextCrowdCommentAt = livehouseCountdownEndsAt + .55f;
        status = SettingsText("准备登台 · 5 秒后开演",
            "GET READY · SET STARTS IN 5");
    }

    private void UpdateLivehousePerformance()
    {
        if (!livehousePerformanceStarted || livehousePerformancePaused ||
            livehousePerformanceFinished || livehouseAudioSource == null ||
            livehouseAudioSource.clip == null)
            return;

        if (livehouseCountdownActive)
        {
            if (Time.unscaledTime < livehouseCountdownEndsAt) return;

            livehouseCountdownActive = false;
            livehouseAudioSource.time = 0f;
            livehouseAudioSource.Play();
            var song = FindMusicFile(livehouseSelectedSongId);
            var songName = song == null ? "" : song.displayName;
            status = SettingsText($"LIVEHOUSE 演出中 · {songName}",
                $"LIVE AT THE LIVEHOUSE · {songName}");
        }

        if (livehousePerformanceDuration <= 0f)
        {
            livehousePerformanceDuration = Mathf.Max(
                livehouseAudioSource.clip.length,
                LivehouseMinimumPerformanceDuration);
            livehousePerformanceElapsed = Mathf.Clamp(
                livehouseAudioSource.time, 0f,
                livehousePerformanceDuration);
            livehouseAudioSource.loop =
                livehouseAudioSource.clip.length + .05f <
                livehousePerformanceDuration;
        }
        livehousePerformanceElapsed = Mathf.Min(
            livehousePerformanceElapsed + Time.unscaledDeltaTime,
            livehousePerformanceDuration);
        var songTime = livehousePerformanceElapsed;
        // Hot-reloading while Play Mode is already running can preserve the
        // previously cached empty chart. Recover in place so the player does
        // not have to stop Play Mode and re-enter the venue.
        if (livehouseGameplay == null ||
            livehouseGameplay.Spawner.Notes.Count == 0)
            EnsureLivehouseGameplay(livehousePerformanceDuration);
        if (livehouseGameplay != null)
        {
            var missesBefore = livehouseGameplay.MissCount;
            livehouseGameplay.Update(songTime);
            if (livehouseGameplay.MissCount > missesBefore)
                TriggerLivehouseFeedback(LivehouseJudgement.Miss,
                    livehouseGameplay.LastDirection,
                    livehouseGameplay.LastDirectionMask);
            HandleLivehouseRhythmInput(songTime);
        }
        UpdateLivehouseCrowdAudio();
        UpdateLivehouseCrowdComments();
        if (songTime < livehousePerformanceDuration) return;

        livehouseAudioSource.Stop();
        livehouseAudioSource.loop = false;
        StopLivehouseCrowdAudio();
        livehouseGameplay?.Complete(songTime);
        GrantLivehousePerformanceRewards();
        livehousePerformanceFinished = true;
        status = SettingsText(
            $"LIVEHOUSE 演出结束 · 收入 ¥{livehouseLastPerformanceIncome} · 粉丝 +{livehouseLastPerformanceFans}",
            $"LIVEHOUSE SET COMPLETE · ¥{livehouseLastPerformanceIncome} · +{livehouseLastPerformanceFans} FANS");
        BeginLivehouseAttackDebugSequence();
    }

    private void BeginLivehouseAttackDebugSequence()
    {
        // Debug flow: every completed set immediately replays the back-door
        // confrontation, even if the one-time story flag was already saved.
        livehouseFirstExitDialogueSeen = false;
        livehouseFirstExitDialoguePending = true;
        livehouseFirstExitDialogueLine = 0;
        livehouseFirstExitDialogueRevealLine = -1;
        livehousePerformanceStarted = false;
        livehousePerformancePaused = false;
        livehouseCountdownActive = false;
        livehouseActive = false;
        livehouseSelectedSongId = "";
        SaveCareerProgress();
    }

    private void GrantLivehousePerformanceRewards()
    {
        if (livehousePerformanceRewardGranted) return;
        if (livehouseData == null) livehouseData = new LivehouseData();
        livehousePerformanceRewardGranted = true;
        livehouseLastPerformanceIncome =
            LivehouseUpgradeManager.PerformanceIncome(
                livehouseData.stageLevel);
        livehouseLastPerformanceFans = 2 +
            livehouseData.posterWallLevel * 2;
        cash += livehouseLastPerformanceIncome;
        fans += livehouseLastPerformanceFans;
        SaveCareerProgress();
    }

    private void ResetLivehouseCrowdComments()
    {
        livehouseCrowdComments.Clear();
        livehouseCrowdCommentSequence = 0;
        livehouseNextCrowdCommentAt = 0f;
        livehousePendingCrowdReply = "";
        livehousePendingCrowdReplyAt = 0f;
        livehouseCrowdMissMilestone = 0;
    }

    private void UpdateLivehouseCrowdComments()
    {
        if (livehouseCountdownActive || livehouseAudioSource == null ||
            !livehouseAudioSource.isPlaying) return;

        var now = Time.unscaledTime;
        if (livehouseHype >= 50f &&
            livehousePendingCrowdReplyVoice == LivehouseCrowdVoice.Hater)
            livehousePendingCrowdReply = "";
        var poorPerformance = livehouseGameplay != null &&
            LivehouseAudienceReactionSystem.IsPoorPerformance(
                livehouseGameplay.PerfectCount, livehouseGameplay.GoodCount,
                livehouseGameplay.MissCount);
        if (poorPerformance && livehouseGameplay.MissCount >=
            livehouseCrowdMissMilestone + 3)
        {
            livehouseCrowdMissMilestone = livehouseGameplay.MissCount;
            livehouseNextCrowdCommentAt = Mathf.Min(
                livehouseNextCrowdCommentAt, now + .15f);
            if (livehousePendingCrowdReplyVoice ==
                LivehouseCrowdVoice.Support)
                livehousePendingCrowdReply = "";
        }
        if (!string.IsNullOrEmpty(livehousePendingCrowdReply) &&
            now >= livehousePendingCrowdReplyAt)
        {
            AddLivehouseCrowdComment(livehousePendingCrowdReply);
            livehousePendingCrowdReply = "";
            livehouseNextCrowdCommentAt = now +
                LivehouseAudienceReactionSystem.CommentInterval(
                    fans, livehouseHype) * .72f;
            return;
        }
        if (now < livehouseNextCrowdCommentAt) return;

        var voice = PickLivehouseCrowdVoice();
        var line = PickLivehouseCrowdLine(voice, LivehouseFameTier(fans));
        AddLivehouseCrowdComment(line);
        ScheduleLivehouseCrowdDebate(voice);
        livehouseNextCrowdCommentAt = now +
            LivehouseAudienceReactionSystem.CommentInterval(
                fans, livehouseHype) *
            UnityEngine.Random.Range(.86f, 1.14f);
    }

    private LivehouseCrowdVoice PickLivehouseCrowdVoice()
    {
        var negativeCommentsUnlocked = livehouseHype < 50f;
        if (negativeCommentsUnlocked && livehouseGameplay != null &&
            LivehouseAudienceReactionSystem.IsPoorPerformance(
                livehouseGameplay.PerfectCount, livehouseGameplay.GoodCount,
                livehouseGameplay.MissCount))
            return LivehouseCrowdVoice.Hater;

        var mix = LivehouseAudienceReactionSystem.MixForFameAndHype(
            fans, livehouseHype);
        if (livehouseGameplay != null &&
            livehouseGameplay.Audience.State == AudienceReactionState.Cheer &&
            UnityEngine.Random.value < .30f)
            return LivehouseCrowdVoice.Support;
        if (negativeCommentsUnlocked && livehouseGameplay != null &&
            livehouseGameplay.Audience.State == AudienceReactionState.Bored &&
            UnityEngine.Random.value < .38f)
            return LivehouseCrowdVoice.Hater;

        var roll = UnityEngine.Random.Range(0, 100);
        if (roll < mix.support) return LivehouseCrowdVoice.Support;
        var voice = roll < mix.support + mix.neutral
            ? LivehouseCrowdVoice.Neutral
            : LivehouseCrowdVoice.Hater;
        return voice == LivehouseCrowdVoice.Hater &&
               !negativeCommentsUnlocked
            ? LivehouseCrowdVoice.Neutral : voice;
    }

    private void AddLivehouseCrowdComment(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        livehouseCrowdComments.Add(new LivehouseCrowdComment
        {
            text = text.Replace("[NAME]", LivehousePlayerName()),
            audienceIndex = livehouseCrowdCommentSequence %
                            LivehouseVisibleAudienceCount(),
            offset = LivehouseCrowdCommentOffset(
                livehouseCrowdCommentSequence)
        });
        livehouseCrowdCommentSequence++;
        while (livehouseCrowdComments.Count > 3)
            livehouseCrowdComments.RemoveAt(0);
    }

    private static Vector2 LivehouseCrowdCommentOffset(int sequence)
    {
        switch (sequence % 6)
        {
            case 1: return new Vector2(24f, -14f);
            case 2: return new Vector2(-30f, 8f);
            case 3: return new Vector2(34f, 3f);
            case 4: return new Vector2(-18f, -18f);
            case 5: return new Vector2(12f, 13f);
            default: return new Vector2(-8f, 0f);
        }
    }

    private string LivehousePlayerName()
    {
        return string.IsNullOrWhiteSpace(playerId)
            ? DisplayPlayerId()
            : playerId.Trim();
    }

    private int LivehouseVisibleAudienceCount()
    {
        var fanTurnout = Mathf.FloorToInt(Mathf.Sqrt(
            Mathf.Max(0, fans) / 20f));
        return Mathf.Clamp(2 + fanTurnout, 2,
            livehouseAudiencePositions.Length);
    }

    private void ScheduleLivehouseCrowdDebate(LivehouseCrowdVoice voice)
    {
        if (fans < 100 || !string.IsNullOrEmpty(livehousePendingCrowdReply))
            return;
        if (livehouseGameplay != null &&
            LivehouseAudienceReactionSystem.IsPoorPerformance(
                livehouseGameplay.PerfectCount, livehouseGameplay.GoodCount,
                livehouseGameplay.MissCount))
            return;
        var shouldReply = voice == LivehouseCrowdVoice.Hater ||
                          livehouseCrowdCommentSequence % 4 == 2 ||
                          fans >= 2000 && UnityEngine.Random.value < .28f;
        if (!shouldReply) return;

        livehousePendingCrowdReplyVoice =
            voice == LivehouseCrowdVoice.Hater
                ? LivehouseCrowdVoice.Support
                : LivehouseCrowdVoice.Hater;
        if (livehousePendingCrowdReplyVoice == LivehouseCrowdVoice.Hater &&
            livehouseHype >= 50f)
            return;
        livehousePendingCrowdReply = PickLivehouseDebateReply(
            livehousePendingCrowdReplyVoice);
        livehousePendingCrowdReplyAt = Time.unscaledTime + 1.15f;
    }

    private static int LivehouseFameTier(int fame)
    {
        if (fame < 20) return 0;
        if (fame < 100) return 1;
        if (fame < 500) return 2;
        if (fame < 2000) return 3;
        if (fame < 5000) return 4;
        return 5;
    }

    private string PickLivehouseDebateReply(LivehouseCrowdVoice voice)
    {
        var supportZh = new[]
        {
            "不，兄弟，你根本没听懂。", "你睡着了吧，这段明明炸了。",
            "[NAME] 一路都是这么练出来的。", "说过誉的再听一遍。"
        };
        var supportEn = new[]
        {
            "Nah bro, you're sleeping.", "Run it back. That part was hard.",
            "[NAME] has been grinding for this.", "Calling this overrated is wild."
        };
        var haterZh = new[]
        {
            "又开始吹了。", "一首好歌不代表实力强。",
            "粉丝滤镜也太厚了。", "吹得比歌强。"
        };
        var haterEn = new[]
        {
            "Here come the fanboys.", "One good song proves nothing.",
            "The fan goggles are crazy.", "The hype is bigger than the music."
        };
        var zh = voice == LivehouseCrowdVoice.Support ? supportZh : haterZh;
        var en = voice == LivehouseCrowdVoice.Support ? supportEn : haterEn;
        var pool = UsesEnglishContent() ? en : zh;
        return pool[UnityEngine.Random.Range(0, pool.Length)];
    }

    private string PickLivehouseCrowdLine(LivehouseCrowdVoice voice,
        int tier)
    {
        string[] zh;
        string[] en;
        LivehouseCrowdLinePool(voice, tier, out zh, out en);
        var pool = UsesEnglishContent() ? en : zh;
        return pool[UnityEngine.Random.Range(0, pool.Length)];
    }

    private static void LivehouseCrowdLinePool(LivehouseCrowdVoice voice,
        int tier, out string[] zh, out string[] en)
    {
        if (tier <= 0)
        {
            if (voice == LivehouseCrowdVoice.Hater)
            {
                zh = new[] { "谁让他上台的？", "兄弟以为自己准备好了 💀", "这不行。", "把麦克风拿走吧。", "退钱。", "没实力但是自信挺足。", "全靠 beat 撑着。" };
                en = new[] { "Who let him on stage?", "Bro thought he was ready 💀", "This ain't it.", "Get this mic away from him.", "My ears are asking for a refund.", "He got a lot of confidence for no reason.", "The beat carried him." };
                return;
            }
            if (voice == LivehouseCrowdVoice.Neutral)
            {
                zh = new[] { "额……还行吧。", "没有那么糟。", "我听过更差的。", "他需要找到自己的风格。", "别太激动。" };
                en = new[] { "Okay... I guess.", "Not terrible.", "I've heard worse.", "He needs to find his sound.", "Don't get too excited." };
                return;
            }
            zh = new[] { "好像有点东西。", "至少他敢上台。", "这一段还真卡上了。" };
            en = new[] { "Something is there, maybe.", "At least he got on stage.", "Okay, that part landed." };
            return;
        }

        if (tier == 1)
        {
            if (voice == LivehouseCrowdVoice.Support)
            {
                zh = new[] { "好吧，他确实可以。", "感觉会火。", "这哥们可能真有东西。", "有点东西。" };
                en = new[] { "Okay, he's actually nice.", "Someone check this guy.", "Bro might have something.", "I wasn't expecting that." };
                return;
            }
            if (voice == LivehouseCrowdVoice.Neutral)
            {
                zh = new[] { "等等，这是谁？", "我是来看笑话的但是……", "比想象中好。", "这个人叫啥。" };
                en = new[] { "Wait, who is this?", "I came here to hate but...", "Better than I expected.", "What's this guy called?" };
                return;
            }
            zh = new[] { "拉完了。", "吹得比歌强。", "就这？", "替人尴尬的毛病犯了。" };
            en = new[] { "Bro peaked in the basement.", "The hype is bigger than the music.", "This ain't it.", "Second-hand embarrassment." };
            return;
        }

        if (tier == 2)
        {
            if (voice == LivehouseCrowdVoice.Support)
            {
                zh = new[] { "[NAME] 终于来了。", "感觉 [NAME] 一直在进步。", "我第一天就在了。", "会更火的。", "[NAME]，udg king。" };
                en = new[] { "[NAME] finally showed up.", "This dude been grinding.", "I've been here since day one.", "People are sleeping on [NAME].", "[NAME]. Underground knows." };
                return;
            }
            if (voice == LivehouseCrowdVoice.Neutral)
            {
                zh = new[] { "比想象中好。", "他在进步。", "不过上一首更好。", "还没火，但是感觉会火。", "继续看看。" };
                en = new[] { "Okay, I see the vision.", "He's improving.", "The last track was better though.", "Not famous yet, but he's cooking.", "Keep watching." };
                return;
            }
            zh = new[] { "全靠 beat 撑着。", "还是老一套地下声音。", "我没看出来哪里强。", "他需要一首更好的歌。" };
            en = new[] { "The beat carried him.", "Same old underground sound.", "I don't see it.", "He needs a better song." };
            return;
        }

        if (tier == 3)
        {
            if (voice == LivehouseCrowdVoice.Support)
            {
                zh = new[] { "[NAME] 粉丝现在到处都是。", "[NAME] 真的一直在进步。", "我第一天就在了。", "地下圈早就知道了。" };
                en = new[] { "[NAME] fans are everywhere now.", "[NAME] has been grinding.", "I've been here since day one.", "Underground knows." };
                return;
            }
            if (voice == LivehouseCrowdVoice.Neutral)
            {
                zh = new[] { "看看还能不能继续。", "上一首其实更好。", "我开始明白了。", "先别急着封神。" };
                en = new[] { "Let's see if he can do it again.", "The last track was better though.", "Okay, I see the vision.", "Don't call him a legend yet." };
                return;
            }
            zh = new[] { "还是不懂为什么这么火。", "一首好歌不代表实力强。", "过誉了。", "吹得比歌强。" };
            en = new[] { "Still don't understand the hype.", "One good song doesn't make you a legend.", "Overrated.", "The hype is bigger than the music." };
            return;
        }

        if (tier == 4)
        {
            if (voice == LivehouseCrowdVoice.Support)
            {
                zh = new[] { "我早知道会这样。", "[NAME] 真的走起来了。", "还记得没人认识他的时候吗？", "这个场地都是因为他变大的。", "太疯狂了。" };
                en = new[] { "I knew this was coming.", "[NAME] really made it out.", "Remember when nobody knew him?", "This venue got bigger because of him.", "That's crazy." };
                return;
            }
            if (voice == LivehouseCrowdVoice.Neutral)
            {
                zh = new[] { "这次确实比上一场稳。", "看看下一首还能不能做到。", "我开始明白为什么有人追了。" };
                en = new[] { "This set is cleaner than the last one.", "Let's see if the next track holds up.", "I'm starting to understand the hype." };
                return;
            }
            zh = new[] { "火了之后变了。", "以前的 [NAME] 更好。", "吹得太过了。", "被商业化了。" };
            en = new[] { "He changed after getting famous.", "Old [NAME] was better.", "Too much hype.", "Industry got to him." };
            return;
        }

        if (voice == LivehouseCrowdVoice.Support)
        {
            zh = new[] { "这个地方创造历史了。", "我在所有人之前就看过 [NAME]。", "以前大家还嘲笑他。", "现在所有人都知道这个名字。", "传奇了。" };
            en = new[] { "This place made history.", "I saw [NAME] before everyone else.", "People used to laugh at this dude.", "Now everybody knows the name.", "Legend status." };
            return;
        }
        if (voice == LivehouseCrowdVoice.Neutral)
        {
            zh = new[] { "名气很大，但这场要靠作品说话。", "下一首才是考验。", "我承认他走出来了。" };
            en = new[] { "Big name, but the music still has to speak.", "The next track is the real test.", "I admit he made it out." };
            return;
        }
        zh = new[] { "过誉了。", "以前的 [NAME] 更好。", "粉丝现在到处都是，歌就一般。", "被商业化了。", "名气比实力大。" };
        en = new[] { "Overrated.", "Old [NAME] was better.", "Fans everywhere, music still mid.", "Industry got to him.", "The fame is bigger than the talent." };
    }

    private void EnsureLivehouseGameplay(float songLength)
    {
        if (livehouseGameplay == null)
            livehouseGameplay = new LivePerformanceManager(1.45f);
        if (livehouseChart == null || livehouseChart.notes == null ||
            livehouseChart.notes.Length == 0)
        {
            var chartAsset = Resources.Load<TextAsset>(LivehouseChartResource);
            var loaded = chartAsset == null
                ? null
                : JsonUtility.FromJson<LivehouseSongChart>(chartAsset.text);
            livehouseChart = loaded != null && loaded.notes != null &&
                             loaded.notes.Length > 0
                ? loaded
                : BuildFallbackLivehouseChart();
        }
        livehouseGameplay.Start(livehouseChart.notes, songLength);
    }

    private static LivehouseSongChart BuildFallbackLivehouseChart()
    {
        var directions = new[]
        {
            "up", "left", "down", "right", "up", "up", "left", "right",
            "down", "left", "up", "right", "left", "down", "right", "up",
            "down", "right", "left", "up", "left", "down", "up", "right",
            "up", "left", "right", "down", "left", "up", "down", "right"
        };
        var notes = new LivehouseChartEvent[directions.Length];
        for (var index = 0; index < directions.Length; index++)
        {
            notes[index] = new LivehouseChartEvent
            {
                time = 1f + index,
                direction = directions[index]
            };
        }
        return new LivehouseSongChart { notes = notes };
    }

    private void HandleLivehouseRhythmInput(float songTime)
    {
        var anyPressed = Input.GetKeyDown(KeyCode.UpArrow) ||
                         Input.GetKeyDown(KeyCode.DownArrow) ||
                         Input.GetKeyDown(KeyCode.LeftArrow) ||
                         Input.GetKeyDown(KeyCode.RightArrow);
        if (!anyPressed) return;

        var directions = new List<LivehouseDirection>(4);
        if (Input.GetKey(KeyCode.UpArrow))
            directions.Add(LivehouseDirection.Up);
        if (Input.GetKey(KeyCode.DownArrow))
            directions.Add(LivehouseDirection.Down);
        if (Input.GetKey(KeyCode.LeftArrow))
            directions.Add(LivehouseDirection.Left);
        if (Input.GetKey(KeyCode.RightArrow))
            directions.Add(LivehouseDirection.Right);
        JudgeLivehouseInput(directions, songTime);
    }

    private void JudgeLivehouseInput(
        IReadOnlyList<LivehouseDirection> directions,
        float songTime)
    {
        var judgement = livehouseGameplay.Judge(directions, songTime);
        if (judgement != LivehouseJudgement.None)
            TriggerLivehouseFeedback(judgement,
                livehouseGameplay.LastDirection,
                livehouseGameplay.LastDirectionMask);
    }

    private void TriggerLivehouseFeedback(LivehouseJudgement judgement,
        LivehouseDirection direction, int directionMask)
    {
        livehouseFeedbackStartedAt = Time.unscaledTime;
        livehouseFeedbackJudgement = judgement;
        livehouseFeedbackDirection = direction;
        livehouseFeedbackDirectionMask = directionMask;
        ApplyLivehouseHype(judgement);
        PlayLivehouseFeedbackSfx(judgement);
    }

    private void ApplyLivehouseHype(LivehouseJudgement judgement)
    {
        var combo = livehouseGameplay == null ? 0 : livehouseGameplay.Combo;
        var gainMultiplier = combo >= 10 ? 1.20f :
            combo >= 5 ? 1.10f : 1f;
        var delta = judgement == LivehouseJudgement.Perfect
            ? 5f * gainMultiplier
            : judgement == LivehouseJudgement.Good
                ? 2f * gainMultiplier
                : judgement == LivehouseJudgement.Miss ? -8f : 0f;
        if (Mathf.Approximately(delta, 0f)) return;

        var previousHypeBand = LivehouseHypeBand(livehouseHype);
        livehouseHype = Mathf.Clamp(livehouseHype + delta, 0f, 100f);
        livehouseLastHypeDelta = delta;
        var judgementName = judgement == LivehouseJudgement.Perfect
            ? "PERFECT" : judgement == LivehouseJudgement.Good
                ? "GOOD" : "MISS";
        livehouseHypeMessage = string.Format("{0} {1}{2:0.#} HYPE",
            judgementName, delta > 0f ? "+" : "", delta);
        livehouseHypeMessageUntil = Time.unscaledTime + 1.25f;
        if (LivehouseHypeBand(livehouseHype) != previousHypeBand)
            livehouseNextCrowdCommentAt = Mathf.Min(
                livehouseNextCrowdCommentAt, Time.unscaledTime + .28f);

        if (judgement == LivehouseJudgement.Miss)
        {
            if (livehouseHype < 50f)
            {
                AddLivehouseCrowdComment(SettingsText("就这？", "That's it?"));
                livehouseNextCrowdCommentAt = Mathf.Max(
                    livehouseNextCrowdCommentAt, Time.unscaledTime + 1.1f);
            }
            return;
        }

        if (combo == 20)
            livehouseHypeMessage = SettingsText(
                "FLOW STATE · 全场都在震动",
                "FLOW STATE · THE WHOLE ROOM IS SHAKING");
        else if (combo == 10)
            livehouseHypeMessage = SettingsText(
                "COMBO x10 · 所有人都跳起来了",
                "COMBO x10 · PEOPLE ARE JUMPING");
        else if (combo == 5)
            livehouseHypeMessage = SettingsText(
                "COMBO x5 · 人群开始热起来了",
                "COMBO x5 · CROWD WARMING UP");
    }

    private static int LivehouseHypeBand(float hype)
    {
        if (hype < 20f) return 0;
        if (hype < 40f) return 1;
        if (hype < 60f) return 2;
        if (hype < 80f) return 3;
        return 4;
    }

    private void PlayLivehouseFeedbackSfx(LivehouseJudgement judgement)
    {
        EnsureLivehouseFeedbackAudio();
        if (livehouseFeedbackAudioSource == null) return;
        var clip = judgement == LivehouseJudgement.Miss
            ? livehouseMissSfxClip : livehouseHitSfxClip;
        if (clip == null) return;

        // Every judgement should read as a single, immediate transient. Stop
        // the preceding cue so rapid corrections never stack into a wash.
        livehouseFeedbackAudioSource.Stop();
        livehouseFeedbackAudioSource.pitch =
            judgement == LivehouseJudgement.Perfect ? 1.04f :
            judgement == LivehouseJudgement.Good ? .94f : .96f;
        livehouseFeedbackAudioSource.PlayOneShot(clip,
            judgement == LivehouseJudgement.Perfect ? .90f :
            judgement == LivehouseJudgement.Good ? .70f : .92f);
    }

    private void EnsureLivehouseFeedbackAudio()
    {
        if (livehouseFeedbackAudioSource == null)
        {
            livehouseFeedbackAudioSource = gameObject.AddComponent<AudioSource>();
            livehouseFeedbackAudioSource.playOnAwake = false;
            livehouseFeedbackAudioSource.loop = false;
            livehouseFeedbackAudioSource.spatialBlend = 0f;
            livehouseFeedbackAudioSource.priority = 0;
            livehouseFeedbackAudioSource.ignoreListenerPause = true;
            livehouseFeedbackAudioSource.bypassEffects = true;
            livehouseFeedbackAudioSource.bypassListenerEffects = true;
            livehouseFeedbackAudioSource.bypassReverbZones = true;
        }
        if (livehouseHitSfxClip == null)
            livehouseHitSfxClip = Resources.Load<AudioClip>(
                "Audio/Livehouse/Hit");
        if (livehouseMissSfxClip == null)
            livehouseMissSfxClip = Resources.Load<AudioClip>(
                "Audio/Livehouse/Miss");
    }

    private void EnsureLivehouseCrowdAudio()
    {
        if (livehouseCrowdAmbienceClip == null)
            livehouseCrowdAmbienceClip = Resources.Load<AudioClip>(
                "Audio/Ambience/" +
                "BRS_Crowd_Ext_Club_The_Boat_Happy_Drunks_Far_3");
        if (livehouseCrowdCheerClip == null)
            livehouseCrowdCheerClip = Resources.Load<AudioClip>(
                "Audio/Ambience/" +
                "BRS_Crowd_Teens_Cheer_Claps-Whistles_Sustained");
        ConfigureLivehouseCrowdSource(ref livehouseCrowdAmbienceSource,
            livehouseCrowdAmbienceClip, 34);
        ConfigureLivehouseCrowdSource(ref livehouseCrowdCheerSource,
            livehouseCrowdCheerClip, 30);
    }

    private void ConfigureLivehouseCrowdSource(ref AudioSource source,
        AudioClip clip, int priority)
    {
        if (source != null)
        {
            if (source.clip == null) source.clip = clip;
            return;
        }
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.priority = priority;
        source.clip = clip;
        source.pitch = 1f;
        source.bypassEffects = false;
        source.bypassListenerEffects = false;
        source.bypassReverbZones = false;
    }

    private void UpdateLivehouseCrowdAudio()
    {
        EnsureLivehouseCrowdAudio();
        var ambienceTarget = livehouseHype <= 60f ? 0f :
            Mathf.InverseLerp(60f, 100f, livehouseHype) * .18f;
        var cheerTarget = livehouseHype <= 75f ? 0f :
            Mathf.InverseLerp(75f, 100f, livehouseHype) * .30f;
        UpdateLivehouseCrowdSource(livehouseCrowdAmbienceSource,
            ambienceTarget, .18f);
        UpdateLivehouseCrowdSource(livehouseCrowdCheerSource,
            cheerTarget, .30f);
    }

    private static void UpdateLivehouseCrowdSource(AudioSource source,
        float targetVolume, float fadeSpeed)
    {
        if (source == null || source.clip == null) return;
        if (targetVolume > .001f && !source.isPlaying)
            source.Play();
        source.volume = Mathf.MoveTowards(source.volume, targetVolume,
            Time.unscaledDeltaTime * fadeSpeed);
        if (targetVolume <= .001f && source.volume <= .001f &&
            source.isPlaying)
            source.Stop();
    }

    private void PauseLivehouseCrowdAudio(bool paused)
    {
        var sources = new[]
        {
            livehouseCrowdAmbienceSource, livehouseCrowdCheerSource
        };
        for (var index = 0; index < sources.Length; index++)
        {
            var source = sources[index];
            if (source == null) continue;
            if (paused) source.Pause();
            else if (source.volume > .001f) source.UnPause();
        }
    }

    private void StopLivehouseCrowdAudio()
    {
        var sources = new[]
        {
            livehouseCrowdAmbienceSource, livehouseCrowdCheerSource
        };
        for (var index = 0; index < sources.Length; index++)
        {
            var source = sources[index];
            if (source == null) continue;
            source.Stop();
            source.volume = 0f;
        }
    }

    private void ToggleLivehousePerformance()
    {
        if (livehouseCountdownActive) return;

        var song = FindMusicFile(livehouseSelectedSongId);
        if (song == null) return;
        if (!livehousePerformanceStarted || livehousePerformanceFinished)
        {
            StartLivehousePerformance(song);
            return;
        }
        if (livehouseAudioSource == null) return;
        if (livehousePerformancePaused)
        {
            livehouseAudioSource.UnPause();
            PauseLivehouseCrowdAudio(false);
            livehousePerformancePaused = false;
            status = SettingsText($"继续表演 · {song.displayName}",
                $"PERFORMANCE RESUMED · {song.displayName}");
        }
        else
        {
            livehouseAudioSource.Pause();
            PauseLivehouseCrowdAudio(true);
            livehousePerformancePaused = true;
            status = SettingsText("演出已暂停", "PERFORMANCE PAUSED");
        }
    }

    private void StopLivehousePerformance()
    {
        if (livehouseAudioSource != null)
        {
            livehouseAudioSource.Stop();
            livehouseAudioSource.loop = false;
        }
        StopLivehouseCrowdAudio();
        livehousePerformanceStarted = false;
        livehousePerformancePaused = false;
        livehousePerformanceFinished = false;
        livehouseCountdownActive = false;
        livehousePosterDraggingIndex = -1;
        livehousePosterResizingIndex = -1;
        livehouseUpgradeOpen = false;
        livehouseUpgradeResumeAfterClose = false;
        livehousePerformanceElapsed = 0f;
        livehousePerformanceDuration = 0f;
        ResetLivehouseCrowdComments();
    }

    private void ExitLivehouse()
    {
        var showFirstExitDialogue = livehousePerformanceFinished &&
                                    !livehouseFirstExitDialogueSeen &&
                                    !livehouseFirstExitDialoguePending;
        StopLivehousePerformance();
        livehouseActive = false;
        livehouseSelectedSongId = "";
        if (showFirstExitDialogue)
        {
            livehouseFirstExitDialoguePending = true;
            livehouseFirstExitDialogueLine = 0;
            livehouseFirstExitDialogueRevealLine = -1;
            SaveCareerProgress();
            return;
        }
        status = SettingsText("已返回地下录音室",
            "BACK AT THE UNDERGROUND STUDIO");
    }

    private void DrawLivehouseFirstExitDialogue()
    {
        if (livehouseBackgroundTexture == null)
        {
            livehouseBackgroundTexture =
                LoadBundledTexture(LivehouseBackgroundResource);
            ConfigureBundledTexture(livehouseBackgroundTexture);
        }
        GUI.color = new Color(.008f, .006f, .013f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        if (livehouseBackgroundTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f),
                livehouseBackgroundTexture, ScaleMode.ScaleAndCrop);
        }
        GUI.color = new Color(0f, 0f, 0f, .82f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        var rivalSpeaking = livehouseFirstExitDialogueLine >= 3;
        if (rivalSpeaking)
            DrawLivehouseFirstExitRival();

        var panel = new Rect(48f, 542f, 1084f, 182f);
        DrawFeyaDialogueFrame(panel);
        var lines = new[]
        {
            SettingsText("演出结束。夜已经很深了。",
                "The show is over. It's late into the night."),
            SettingsText("散场的人群逐渐离开。",
                "The crowd gradually drifts away."),
            SettingsText("你推开后门。一个身影挡在你面前。",
                "You push open the back door. A figure blocks your way."),
            SettingsText("挺开心啊？\n\n第一次上台，就觉得自己火了？",
                "Feeling good?\n\nOne night onstage and you think you're famous?"),
            SettingsText("你在battle里赢我一次，不代表你就是谁。\n\n别忘了，这个圈子不是你想进就能进的。",
                "You beat me once in a battle. That doesn't make you anybody.\n\nDon't forget: you don't get into this scene just because you want to."),
            SettingsText("今晚，我让你记住一件事。\n\n不是会写几句词 就能在这个圈子里混的",
                "Tonight, I'll make sure you remember one thing.\n\nA few bars won't earn you a place in this scene.")
        };
        var lineIndex = Mathf.Clamp(livehouseFirstExitDialogueLine, 0,
            lines.Length - 1);
        if (livehouseFirstExitDialogueRevealLine != lineIndex)
        {
            livehouseFirstExitDialogueRevealLine = lineIndex;
            livehouseFirstExitDialogueLineStartedAt = Time.unscaledTime;
            livehouseFirstExitDialogueLastVisibleCount = 0;
        }
        var text = lines[lineIndex];
        const float charactersPerSecond = 20f;
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(
            (Time.unscaledTime - livehouseFirstExitDialogueLineStartedAt) *
            charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;
        if (Event.current.type == EventType.Repaint)
            UpdatePixelDialogueBlip(text, visibleCount,
                ref livehouseFirstExitDialogueLastVisibleCount,
                rivalSpeaking ? .91f : .78f, .020f, .70f);
        if (rivalSpeaking)
        {
            var speakerStyle = new GUIStyle(phoneNavStyle)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            speakerStyle.normal.textColor = warning;
            GUI.color = Color.white;
            GUI.Label(new Rect(panel.x + 43f, panel.y + 9f,
                panel.width - 86f, 25f),
                DissOpponentNames[FirstStoryDissOpponentProfileIndex],
                speakerStyle);
        }
        var textStyle = new GUIStyle(phoneHeaderStyle)
        {
            fontSize = rivalSpeaking ? 24 : 27,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        textStyle.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 43f,
            panel.y + (rivalSpeaking ? 34f : 29f),
            panel.width - 110f, rivalSpeaking ? 123f : 105f),
            text.Substring(0, visibleCount), textStyle);
        if (complete)
            GUI.Label(new Rect(panel.xMax - 70f, panel.yMax - 52f,
                40f, 32f), "›", ContinueArrowStyle());

        if (Event.current.type == EventType.KeyDown &&
            (Event.current.keyCode == KeyCode.Space ||
             Event.current.keyCode == KeyCode.Return))
        {
            AdvanceLivehouseFirstExitDialogue(lines.Length, text.Length,
                complete, charactersPerSecond);
            Event.current.Use();
        }
        else if (UiButton(new Rect(0f, 0f, 1180f, 760f),
                     GUIContent.none, GUIStyle.none))
            AdvanceLivehouseFirstExitDialogue(lines.Length, text.Length,
                complete, charactersPerSecond);
        GUI.color = Color.white;
    }

    private void DrawLivehouseFirstExitRival()
    {
        EnsureBpmRhythmCombatVisuals();
        var rival = bpmRhythmOpponentTexture;
        if (rival == null) return;
        var fighter = new Rect(480f, 92f, 220f, 440f);
        var frame = new Rect(
            BpmRhythmEnemyCombatFrameEdges[0] / (float)rival.width, 0f,
            (BpmRhythmEnemyCombatFrameEdges[1] -
             BpmRhythmEnemyCombatFrameEdges[0]) / (float)rival.width, 1f);
        GUI.color = new Color(.9f, .12f, .28f, .25f);
        GUI.DrawTextureWithTexCoords(new Rect(fighter.x - 10f,
            fighter.y - 5f, fighter.width + 20f,
            fighter.height + 10f), rival, frame, true);
        GUI.color = new Color(.72f, .66f, .72f, .98f);
        GUI.DrawTextureWithTexCoords(fighter, rival, frame, true);
        GUI.color = Color.white;
    }

    private void AdvanceLivehouseFirstExitDialogue(int lineCount,
        int textLength, bool complete, float charactersPerSecond)
    {
        if (!complete)
        {
            livehouseFirstExitDialogueLineStartedAt = Time.unscaledTime -
                textLength / charactersPerSecond;
            livehouseFirstExitDialogueLastVisibleCount = textLength;
            return;
        }
        livehouseFirstExitDialogueLine++;
        livehouseFirstExitDialogueRevealLine = -1;
        if (livehouseFirstExitDialogueLine < lineCount) return;
        StartBpmRhythmPrototype();
        livehouseFirstExitDialoguePending = false;
        livehouseFirstExitDialogueSeen = true;
        SaveCareerProgress();
    }

    private void DrawLivehouseView()
    {
        if (livehousePerformanceStarted &&
            (livehouseGameplay == null ||
             livehouseGameplay.Spawner.Notes.Count == 0) &&
            livehouseAudioSource != null && livehouseAudioSource.clip != null)
        {
            EnsureLivehouseGameplay(livehousePerformanceDuration);
            livehouseGameplay.Update(livehousePerformanceElapsed);
        }

        if (livehouseBackgroundTexture == null)
        {
            livehouseBackgroundTexture =
                LoadBundledTexture(LivehouseBackgroundResource);
            if (livehouseBackgroundTexture != null)
            {
                livehouseBackgroundTexture.filterMode = FilterMode.Point;
                livehouseBackgroundTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }

        GUI.color = new Color(.008f, .006f, .013f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        if (livehouseBackgroundTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f),
                livehouseBackgroundTexture, ScaleMode.ScaleAndCrop);
        }
        GUI.color = new Color(.03f, .012f, .02f, .09f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = new Color(0f, 0f, 0f, .09f);
        for (var y = 1; y < 760; y += 4)
            GUI.DrawTexture(new Rect(0f, y, 1180f, 1f), whiteTexture);
        var stageMatrix = GUI.matrix;
        var sceneImpact = LivehouseSceneImpactOffset();
        GUI.matrix = stageMatrix * Matrix4x4.Translate(
            new Vector3(sceneImpact.x, sceneImpact.y, 0f));
        DrawLivehouseEvolutionDecor();
        DrawLivehousePerformer();
        DrawLivehouseAudience();
        DrawLivehouseLightingOverlay();
        GUI.matrix = stageMatrix;
        GUI.color = Color.white;

        var song = FindMusicFile(livehouseSelectedSongId);
        DrawLivehouseNowPlaying(song);
        DrawLivehouseHypeHud();
        DrawLivehouseScoreHud();
        DrawLivehouseRhythmTrack();
        DrawLivehouseCrowdComments();

        if (!livehousePerformanceFinished && !livehouseUpgradeOpen)
        {
            var back = new Rect(22f, 684f, 178f, 50f);
            DrawLivehouseButtonFace(back,
                SettingsText("‹ 返回录音室", "‹ BACK TO STUDIO"), beatIce,
                back.Contains(Event.current.mousePosition));
            UseHandCursor(back);
            if (UiButton(back, new GUIContent("", SettingsText(
                    "结束演出并返回主页面", "END THE SET AND RETURN HOME")),
                    GUIStyle.none))
            {
                ExitLivehouse();
                return;
            }

            var upgrades = new Rect(216f, 684f, 220f, 50f);
            DrawLivehouseButtonFace(upgrades,
                SettingsText("升级场地", "VENUE UPGRADES"),
                new Color(1f, .72f, .25f),
                !livehouseCountdownActive &&
                upgrades.Contains(Event.current.mousePosition));
            var upgradeEnabled = GUI.enabled;
            GUI.enabled = upgradeEnabled && !livehouseCountdownActive;
            if (!livehouseCountdownActive) UseHandCursor(upgrades);
            if (UiButton(upgrades, GUIContent.none, GUIStyle.none))
                OpenLivehouseUpgradePanel();
            GUI.enabled = upgradeEnabled;

            var control = new Rect(927f, 684f, 231f, 50f);
            var controlLabel = livehouseCountdownActive
                ? SettingsText("准备开演…", "GET READY…")
                : !livehousePerformanceStarted
                ? SettingsText("开始表演", "START PERFORMANCE")
                : livehousePerformancePaused
                    ? SettingsText("继续演出", "RESUME SET")
                    : SettingsText("暂停演出", "PAUSE SET");
            DrawLivehouseButtonFace(control, controlLabel, beatRose,
                !livehouseCountdownActive &&
                control.Contains(Event.current.mousePosition));
            if (!livehouseCountdownActive) UseHandCursor(control);
            if (!livehouseCountdownActive &&
                UiButton(control, GUIContent.none, GUIStyle.none))
                ToggleLivehousePerformance();
        }
        if (livehouseUpgradeOpen)
            DrawLivehouseUpgradePanel();
        else
        {
            if (livehouseCountdownActive)
                DrawLivehouseCountdown();
            if (livehousePerformancePaused)
                DrawLivehousePausedOverlay();
            if (livehousePerformanceFinished)
                DrawLivehouseResult(song);
        }
        GUI.color = Color.white;
    }

    private void DrawLivehouseScoreHud()
    {
        var scorePanel = new Rect(780f, 18f, 170f, 92f);
        var comboPanel = new Rect(960f, 18f, 200f, 92f);
        DrawLivehouseHudPanel(scorePanel, beatIce);
        DrawLivehouseHudPanel(comboPanel, beatRose);

        var label = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        label.normal.textColor = new Color(.77f, .79f, .86f);
        GUI.color = Color.white;
        GUI.Label(new Rect(scorePanel.x + 14f, scorePanel.y + 8f,
            scorePanel.width - 28f, 18f),
            "LIVE SCORE", label);
        GUI.Label(new Rect(comboPanel.x + 14f, comboPanel.y + 8f,
            comboPanel.width - 28f, 18f),
            SettingsText("节奏连击", "FLOW COMBO"), label);

        var value = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 27,
            fontStyle = FontStyle.Bold
        };
        value.normal.textColor = Color.white;
        var score = livehouseGameplay == null ? 0 : livehouseGameplay.Score;
        var combo = livehouseGameplay == null ? 0 : livehouseGameplay.Combo;
        GUI.Label(new Rect(scorePanel.x + 14f, scorePanel.y + 27f,
            scorePanel.width - 28f, 36f), score.ToString("000000"), value);
        value.fontSize = 25;
        value.normal.textColor = combo >= 5
            ? new Color(1f, .72f, .25f) : beatRose;
        GUI.Label(new Rect(comboPanel.x + 14f, comboPanel.y + 27f,
            comboPanel.width - 28f, 36f), $"FLOW x{combo}", value);

        GUI.color = new Color(.33f, .32f, .40f, .75f);
        GUI.DrawTexture(new Rect(scorePanel.x + 14f, scorePanel.y + 66f,
            scorePanel.width - 28f, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(comboPanel.x + 14f, comboPanel.y + 66f,
            comboPanel.width - 28f, 1f), whiteTexture);
        var footer = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 7,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        footer.normal.textColor = new Color(.48f, .48f, .58f);
        GUI.color = Color.white;
        GUI.Label(new Rect(scorePanel.x + 14f, scorePanel.y + 69f,
            scorePanel.width - 28f, 15f), "BEAT · FLOW · IMPACT", footer);
        GUI.Label(new Rect(comboPanel.x + 14f, comboPanel.y + 69f,
            comboPanel.width - 28f, 15f),
            SettingsText("保持节奏，别失误。", "NO MISTAKE. KEEP GOING."),
            footer);
        GUI.color = Color.white;
    }

    private void DrawLivehouseHypeHud()
    {
        var panel = new Rect(550f, 18f, 220f, 92f);
        var flowActive = livehouseGameplay != null &&
                         livehouseGameplay.Combo >= 20;
        var pulse = flowActive
            ? .78f + Mathf.Sin(Time.unscaledTime * 8f) * .22f : 1f;
        var accent = flowActive
            ? new Color(1f, .72f, .18f, pulse)
            : Color.Lerp(beatIce, beatRose, livehouseHype / 100f);

        DrawLivehouseHudPanel(panel, accent);

        var header = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            fontStyle = FontStyle.Bold
        };
        header.normal.textColor = accent;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 14f, panel.y + 7f,
            panel.width - 28f, 20f), flowActive ? "🔥 FLOW STATE" :
            "🔥 CROWD HYPE", header);

        var value = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 20,
            fontStyle = FontStyle.Bold
        };
        value.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 143f, panel.y + 5f, 61f, 23f),
            $"{Mathf.RoundToInt(livehouseHype)}%", value);

        var track = new Rect(panel.x + 14f, panel.y + 35f,
            panel.width - 28f, 20f);
        const float segmentGap = 2f;
        var segmentWidth = (track.width - segmentGap * 9f) / 10f;
        for (var segment = 0; segment < 10; segment++)
        {
            var segmentRect = new Rect(track.x +
                segment * (segmentWidth + segmentGap), track.y,
                segmentWidth, track.height);
            GUI.color = new Color(.12f, .11f, .17f, .96f);
            GUI.DrawTexture(segmentRect, whiteTexture);
            var fill = Mathf.Clamp01(livehouseHype / 10f - segment);
            if (fill <= 0f) continue;
            GUI.color = accent;
            GUI.DrawTexture(new Rect(segmentRect.x, segmentRect.y,
                segmentRect.width * fill, segmentRect.height), whiteTexture);
        }

        GUI.color = new Color(.33f, .32f, .40f, .75f);
        GUI.DrawTexture(new Rect(panel.x + 14f, panel.y + 63f,
            panel.width - 28f, 1f), whiteTexture);

        var message = Time.unscaledTime <= livehouseHypeMessageUntil
            ? livehouseHypeMessage
            : LivehouseHypeStatusText();
        var messageStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 7,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        messageStyle.normal.textColor = livehouseLastHypeDelta < 0f &&
                                        Time.unscaledTime <=
                                        livehouseHypeMessageUntil
            ? warning : new Color(.82f, .80f, .88f);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 14f, panel.y + 67f,
            panel.width - 28f, 16f), message, messageStyle);
        GUI.color = Color.white;
    }

    private string LivehouseHypeStatusText()
    {
        if (livehouseGameplay != null && livehouseGameplay.Combo >= 20)
            return SettingsText("全场正在震动", "THE ROOM IS SHAKING");
        if (livehouseHype >= 75f)
            return SettingsText("所有人都跳起来了", "PEOPLE ARE JUMPING");
        if (livehouseHype >= 50f)
            return SettingsText("人群开始热起来了", "CROWD WARMING UP");
        if (livehouseHype <= 20f)
            return SettingsText("人群正在失去兴趣", "CROWD LOSING INTEREST");
        return SettingsText("抓住现场节奏", "WIN THE ROOM");
    }

    private void DrawLivehouseRhythmTrack()
    {
        if (livehouseGameplay == null || !livehousePerformanceStarted ||
            livehouseCountdownActive)
            return;

        var impactOffset = LivehouseTrackImpactOffset();
        var panel = new Rect(42f + impactOffset.x,
            130f + impactOffset.y, 370f, 530f);
        GUI.color = new Color(.004f, .003f, .011f, .86f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(.35f, .28f, .39f, .78f);
        DrawLivehousePixelFrame(panel, 1f);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .88f);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2f),
            whiteTexture);

        var titleStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 20,
            fontStyle = FontStyle.Bold
        };
        titleStyle.normal.textColor = beatRose;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 12f, panel.y + 9f,
            panel.width - 24f, 28f), "//  DOUBLE HIT  //", titleStyle);
        var subtitleStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 9,
            fontStyle = FontStyle.Bold
        };
        subtitleStyle.normal.textColor = new Color(.82f, .80f, .87f);
        GUI.Label(new Rect(panel.x + 12f, panel.y + 37f,
            panel.width - 24f, 18f),
            SettingsText("双键需要同时按下", "HIT BOTH KEYS TOGETHER"),
            subtitleStyle);

        var laneTop = panel.y + 66f;
        var judgeY = panel.y + 376f;
        const float laneWidth = 67f;
        const float laneGap = 14f;
        var laneStart = panel.x + 23f;
        var directions = new[]
        {
            LivehouseDirection.Left, LivehouseDirection.Down,
            LivehouseDirection.Up, LivehouseDirection.Right
        };
        for (var lane = 0; lane < directions.Length; lane++)
        {
            var x = laneStart + lane * (laneWidth + laneGap);
            var laneAccent = lane == 0 || lane == 3 ? beatRose : beatIce;
            GUI.color = lane == 0 || lane == 3
                ? new Color(.075f, .025f, .064f, .62f)
                : new Color(.018f, .055f, .070f, .62f);
            GUI.DrawTexture(new Rect(x, laneTop, laneWidth,
                judgeY - laneTop), whiteTexture);
            GUI.color = new Color(laneAccent.r, laneAccent.g,
                laneAccent.b, .20f);
            DrawLivehousePixelFrame(new Rect(x, laneTop, laneWidth,
                judgeY - laneTop), 1f);
        }

        GUI.color = new Color(1f, .25f, .55f, .92f);
        GUI.DrawTexture(new Rect(panel.x, judgeY - 3f,
            panel.width, 4f), whiteTexture);
        GUI.color = new Color(1f, .25f, .55f, .18f);
        GUI.DrawTexture(new Rect(panel.x, judgeY - 9f,
            panel.width, 16f), whiteTexture);

        var songTime = livehousePerformanceElapsed;
        var notes = livehouseGameplay.Spawner.Notes;
        for (var index = 0; index < notes.Count; index++)
        {
            var note = notes[index];
            if (!note.Spawned || note.Resolved) continue;
            var delta = note.HitTime - songTime;
            var normalized = 1f - delta / note.LeadTime;
            var y = Mathf.Lerp(laneTop + 8f, judgeY,
                Mathf.Clamp01(normalized));
            if (delta < 0f)
                y += Mathf.Clamp01(-delta / LivePerformanceManager.GoodWindow) *
                     32f;
            var lane = LivehouseLane(note.Direction);
            var x = laneStart + lane * (laneWidth + laneGap);
            var close = Mathf.Abs(delta) <=
                        LivePerformanceManager.PerfectWindow;
            var noteColor = lane == 0 || lane == 3 ? beatRose : beatIce;
            DrawLivehouseTrackNote(new Rect(x, y - 5f,
                laneWidth, 48f), note.Direction, noteColor, close);
        }

        DrawLivehouseImpactFx(laneStart, laneTop, judgeY, laneWidth,
            laneGap);

        for (var lane = 0; lane < directions.Length; lane++)
        {
            var direction = directions[lane];
            var pressed = LivehouseDirectionPressed(direction);
            var idleColor = new Color(.50f, .48f, .57f, .72f);
            var pressedColor = lane == 0 || lane == 3
                ? beatRose : beatIce;
            var button = new Rect(laneStart + lane * (laneWidth + laneGap),
                judgeY + 17f, laneWidth, 49f);
            if (pressed && studioLampGlowTexture != null)
            {
                GUI.color = new Color(pressedColor.r, pressedColor.g,
                    pressedColor.b, .35f);
                GUI.DrawTexture(new Rect(button.x - 12f, button.y - 10f,
                    button.width + 24f, button.height + 20f),
                    studioLampGlowTexture, ScaleMode.StretchToFill, true);
            }
            DrawLivehouseArrow(button, direction,
                pressed ? pressedColor : idleColor, false);
        }

        DrawLivehouseJudgement(impactOffset);
        GUI.color = Color.white;
    }

    private void DrawLivehouseTrackNote(Rect rect,
        LivehouseDirection direction, Color color, bool close)
    {
        if (studioLampGlowTexture != null)
        {
            GUI.color = new Color(color.r, color.g, color.b,
                close ? .54f : .28f);
            GUI.DrawTexture(new Rect(rect.x - 13f, rect.y - 10f,
                rect.width + 26f, rect.height + 20f),
                studioLampGlowTexture, ScaleMode.StretchToFill, true);
        }
        var shadow = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = close ? 39 : 35,
            fontStyle = FontStyle.Bold
        };
        shadow.normal.textColor = new Color(0f, 0f, 0f, .90f);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 3f,
            rect.width, rect.height), LivehouseArrowGlyph(direction), shadow);
        var style = new GUIStyle(shadow);
        style.normal.textColor = close ? Color.white : color;
        GUI.Label(rect, LivehouseArrowGlyph(direction), style);
    }

    private static bool LivehouseDirectionPressed(
        LivehouseDirection direction)
    {
        switch (direction)
        {
            case LivehouseDirection.Left:
                return Input.GetKey(KeyCode.LeftArrow);
            case LivehouseDirection.Down:
                return Input.GetKey(KeyCode.DownArrow);
            case LivehouseDirection.Up:
                return Input.GetKey(KeyCode.UpArrow);
            default:
                return Input.GetKey(KeyCode.RightArrow);
        }
    }

    private Vector2 LivehouseTrackImpactOffset()
    {
        var age = Time.unscaledTime - livehouseFeedbackStartedAt;
        if (age < 0f || age > .24f) return Vector2.zero;
        var fade = 1f - age / .24f;
        var strength = livehouseFeedbackJudgement ==
                       LivehouseJudgement.Perfect ? 5f :
            livehouseFeedbackJudgement == LivehouseJudgement.Good ? 2.2f :
            4f;
        return new Vector2(Mathf.Sin(age * 192f) * strength * fade,
            Mathf.Sin(age * 147f + .7f) * strength * .42f * fade);
    }

    private Vector2 LivehouseSceneImpactOffset()
    {
        var offset = Vector2.zero;
        var age = Time.unscaledTime - livehouseFeedbackStartedAt;
        if (livehouseFeedbackJudgement == LivehouseJudgement.Perfect &&
            age >= 0f && age <= .20f)
        {
            var fade = 1f - age / .20f;
            offset += new Vector2(Mathf.Sin(age * 175f) * 2.6f * fade,
                Mathf.Sin(age * 139f + .8f) * 1.4f * fade);
        }
        if (livehouseGameplay != null && livehouseGameplay.Combo >= 20)
            offset += new Vector2(
                Mathf.Sin(Time.unscaledTime * 31f) * 1.2f,
                Mathf.Sin(Time.unscaledTime * 27f + .4f) * .7f);
        return offset;
    }

    private void DrawLivehouseImpactFx(float laneStart, float laneTop,
        float judgeY, float laneWidth, float laneGap)
    {
        var age = Time.unscaledTime - livehouseFeedbackStartedAt;
        if (livehouseFeedbackJudgement == LivehouseJudgement.None ||
            age < 0f || age > .42f)
            return;

        var progress = Mathf.Clamp01(age / .42f);
        var fade = 1f - progress;
        var color = livehouseFeedbackJudgement ==
                    LivehouseJudgement.Perfect
            ? new Color(1f, .75f, .22f)
            : livehouseFeedbackJudgement == LivehouseJudgement.Good
                ? beatIce : warning;

        GUI.color = new Color(color.r, color.g, color.b, fade * .92f);
        var trackWidth = laneWidth * 4f + laneGap * 3f;
        GUI.DrawTexture(new Rect(laneStart - 8f, judgeY - 7f,
            trackWidth + 16f, 10f), whiteTexture);

        var directionMask = livehouseFeedbackDirectionMask == 0
            ? 1 << (int)livehouseFeedbackDirection
            : livehouseFeedbackDirectionMask;
        const float buttonTopOffset = 17f;
        const float buttonHeight = 49f;
        var buttonCenterY = judgeY + buttonTopOffset + buttonHeight * .5f;
        var directions = new[]
        {
            LivehouseDirection.Left, LivehouseDirection.Down,
            LivehouseDirection.Up, LivehouseDirection.Right
        };
        for (var index = 0; index < directions.Length; index++)
        {
            var direction = directions[index];
            if ((directionMask & (1 << (int)direction)) == 0) continue;
            var lane = LivehouseLane(direction);
            var laneX = laneStart + lane * (laneWidth + laneGap);

            GUI.color = new Color(color.r, color.g, color.b,
                fade * (livehouseFeedbackJudgement ==
                        LivehouseJudgement.Perfect ? .28f : .18f));
            GUI.DrawTexture(new Rect(laneX, laneTop, laneWidth,
                judgeY - laneTop), whiteTexture);

            var expansion = progress * 72f;
            var burst = new Rect(laneX + laneWidth * .5f -
                (laneWidth + expansion) * .5f,
                buttonCenterY - (buttonHeight + expansion) * .5f,
                laneWidth + expansion, buttonHeight + expansion);
            GUI.color = new Color(color.r, color.g, color.b, fade);
            DrawLivehousePixelFrame(burst, progress < .34f ? 4f : 2f);

            if (livehouseFeedbackJudgement == LivehouseJudgement.Perfect)
            {
                var inner = new Rect(burst.x + 12f, burst.y + 9f,
                    burst.width - 24f, burst.height - 18f);
                GUI.color = new Color(1f, 1f, 1f, fade * .72f);
                DrawLivehousePixelFrame(inner, 2f);
            }
            else if (livehouseFeedbackJudgement == LivehouseJudgement.Miss)
            {
                for (var strip = 0; strip < 4; strip++)
                {
                    var stripDirection = strip % 2 == 0 ? -1f : 1f;
                    GUI.color = new Color(color.r, color.g, color.b,
                        fade * (.42f + strip * .09f));
                    GUI.DrawTexture(new Rect(laneX + stripDirection *
                        (8f + progress * 24f),
                        buttonCenterY - 30f + strip * 19f,
                        laneWidth, 4f), whiteTexture);
                }
            }
        }
        GUI.color = Color.white;
    }

    private static int LivehouseLane(LivehouseDirection direction)
    {
        switch (direction)
        {
            case LivehouseDirection.Left: return 0;
            case LivehouseDirection.Down: return 1;
            case LivehouseDirection.Up: return 2;
            default: return 3;
        }
    }

    private void DrawLivehouseArrow(Rect rect, LivehouseDirection direction,
        Color accent, bool solid)
    {
        GUI.color = solid
            ? new Color(.015f, .012f, .027f, .98f)
            : new Color(.015f, .012f, .027f, .45f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accent;
        DrawLivehousePixelFrame(rect, solid ? 3f : 2f);
        var style = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 29,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = accent;
        GUI.color = Color.white;
        GUI.Label(rect, LivehouseArrowGlyph(direction), style);
    }

    private static string LivehouseArrowGlyph(LivehouseDirection direction)
    {
        switch (direction)
        {
            case LivehouseDirection.Up: return "↑";
            case LivehouseDirection.Down: return "↓";
            case LivehouseDirection.Left: return "←";
            default: return "→";
        }
    }

    private void DrawLivehouseJudgement(Vector2 impactOffset)
    {
        var age = Time.unscaledTime - livehouseFeedbackStartedAt;
        if (livehouseFeedbackJudgement == LivehouseJudgement.None ||
            age < 0f || age > .72f)
            return;
        string text;
        Color color;
        switch (livehouseFeedbackJudgement)
        {
            case LivehouseJudgement.Perfect:
                text = "//  PERFECT!  //";
                color = beatIce;
                break;
            case LivehouseJudgement.Good:
                text = "//  GOOD  //";
                color = beatIce;
                break;
            default:
                text = "MISS";
                color = warning;
                break;
        }
        var style = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 21,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = color;
        GUI.color = Color.white;
        var rise = Mathf.Clamp01(age / .72f) * 13f;
        GUI.Label(new Rect(54f + impactOffset.x,
            588f + impactOffset.y - rise, 346f, 42f), text, style);
    }

    private void DrawLivehouseAudience()
    {
        var state = livehouseGameplay == null
            ? AudienceReactionState.Idle
            : livehouseGameplay.Audience.State;
        var feedbackAge = Time.unscaledTime - livehouseFeedbackStartedAt;
        if (feedbackAge >= 0f && feedbackAge <= .70f)
        {
            if (livehouseFeedbackJudgement == LivehouseJudgement.Perfect)
                state = AudienceReactionState.Cheer;
            else if (livehouseFeedbackJudgement == LivehouseJudgement.Miss)
                state = AudienceReactionState.Bored;
        }
        else if (livehouseHype <= 20f)
            state = AudienceReactionState.Bored;
        else if (livehouseGameplay != null &&
                 (livehouseGameplay.Combo >= 10 || livehouseHype >= 75f))
            state = AudienceReactionState.Cheer;
        SetLivehouseAudiencePositions();
        if (livehouseAudienceTexture == null)
        {
            livehouseAudienceTexture =
                LoadBundledTexture(LivehouseAudienceResource);
            ConfigureBundledTexture(livehouseAudienceTexture);
        }

        var count = LivehouseVisibleAudienceCount();
        for (var drawOrder = 0; drawOrder < count; drawOrder++)
        {
            var slot = LivehouseAudienceDrawSlot(drawOrder, count);
            var variant = LivehouseAudienceVariantOrder[
                slot % LivehouseAudienceVariantOrder.Length];
            var body = LivehouseAudienceBody(slot, variant);
            var phase = slot * 1.37f;
            if (livehouseAudienceTexture != null)
            {
                DrawLivehouseAudienceSprite(body,
                    LivehouseAudienceFrameUv(variant, state, phase),
                    phase, state);
                continue;
            }

            DrawLivehouseAudienceMember(body.x + body.width * .42f,
                body.y + body.height * .31f, phase, state,
                variant % 2 == 1);
        }
    }

    private Rect LivehouseAudienceBody(int slot, int variant)
    {
        var wide = variant % 2 == 1;
        var scale = LivehouseAudienceScales[slot];
        var position = livehouseAudiencePositions[slot];
        // The wide atlas frames are 120x256, not 136x272. Preserve each
        // character's original floor contact while correcting that stretch.
        var previousScale = slot == 1 ? 1f : scale;
        var previousHeight = (wide ? 272f : 256f) * previousScale;
        var height = 256f * scale;
        return new Rect(position.x, position.y + previousHeight - height,
            (wide ? 120f : 128f) * scale, height);
    }

    private void SetLivehouseAudiencePositions()
    {
        for (var index = 0; index < livehouseAudiencePositions.Length;
             index++)
            livehouseAudiencePositions[index] =
                LivehouseAudienceLayout[index];
    }

    private int LivehouseAudienceDrawSlot(int drawOrder, int count)
    {
        var selectedSlot = -1;
        var selectedY = float.MaxValue;
        for (var slot = 0; slot < count; slot++)
        {
            var alreadyDrawn = 0;
            for (var candidate = 0; candidate < count; candidate++)
            {
                if (livehouseAudiencePositions[candidate].y <
                    livehouseAudiencePositions[slot].y)
                    alreadyDrawn++;
            }
            if (alreadyDrawn != drawOrder) continue;
            if (livehouseAudiencePositions[slot].y >= selectedY) continue;
            selectedSlot = slot;
            selectedY = livehouseAudiencePositions[slot].y;
        }
        return selectedSlot >= 0 ? selectedSlot : drawOrder;
    }

    private void DrawLivehouseAudienceSprite(Rect body, Rect sourceUv,
        float phase, AudienceReactionState state)
    {
        var time = livehousePerformancePaused
            ? livehouseAudioSource == null ? 0f : livehouseAudioSource.time
            : Time.unscaledTime;
        var bob = state == AudienceReactionState.Bored
            ? 0f : Mathf.Sin(time * (state == AudienceReactionState.Cheer
                ? 6.2f : 2.1f) + phase) *
                (state == AudienceReactionState.Cheer ? 8f : 2f);
        var sway = state == AudienceReactionState.Bored
            ? 0f : Mathf.Sin(time * 1.8f + phase) *
                (state == AudienceReactionState.Cheer ? 6f : 2f);

        body.x += sway;
        body.y += bob;
        GUI.color = state == AudienceReactionState.Bored
            ? new Color(.62f, .65f, .75f, .78f)
            : state == AudienceReactionState.Cheer
                ? Color.white
                : new Color(.91f, .91f, .96f, .96f);
        GUI.DrawTextureWithTexCoords(body, livehouseAudienceTexture,
            sourceUv, true);
        GUI.color = Color.white;
    }

    private static Rect LivehouseAudienceFrameUv(int audienceVariant,
        AudienceReactionState state, float phase)
    {
        var time = Time.unscaledTime + phase;
        var row = audienceVariant / 2;
        var secondCharacter = audienceVariant % 2 == 1;
        int frame;
        float x;
        float width;
        if (row < 2)
        {
            if (secondCharacter)
            {
                frame = state == AudienceReactionState.Bored ? 4 :
                    state == AudienceReactionState.Cheer
                        ? 2 + Mathf.FloorToInt(time * 4.5f) % 2
                        : Mathf.FloorToInt(time * 1.25f) % 2;
                LivehouseTopRowSecondCharacterCrop(row, frame,
                    out x, out width);
            }
            else
            {
                frame = state == AudienceReactionState.Bored ? 2 :
                    state == AudienceReactionState.Cheer
                        ? 3 + Mathf.FloorToInt(time * 4.5f) % 2
                        : Mathf.FloorToInt(time * 1.25f) % 2;
                x = frame * 128f;
                width = 128f;
            }
        }
        else
        {
            frame = state == AudienceReactionState.Bored ? 5 :
                state == AudienceReactionState.Cheer
                    ? 2 + Mathf.FloorToInt(time * 4.5f) % 2
                    : Mathf.FloorToInt(time * 1.25f) % 2;
            if (secondCharacter)
            {
                width = 120f;
                x = 816f + frame * width;
            }
            else
            {
                width = 128f;
                x = frame * width;
            }
        }

        const float atlasWidth = 1536f;
        const float atlasHeight = 1024f;
        var sourceY = row * 256f;
        const float sourceHeight = 256f;
        return new Rect(x / atlasWidth,
            1f - (sourceY + sourceHeight) / atlasHeight,
            width / atlasWidth, sourceHeight / atlasHeight);
    }

    private static void LivehouseTopRowSecondCharacterCrop(int row,
        int frame, out float x, out float width)
    {
        if (row == 0)
        {
            x = 896f + frame * 120f;
            width = 120f;
            return;
        }

        switch (frame)
        {
            case 0:
                x = 896f;
                width = 120f;
                return;
            case 1:
                x = 1016f;
                width = 126f;
                return;
            case 2:
                x = 1143f;
                width = 103f;
                return;
            case 3:
                x = 1246f;
                width = 144f;
                return;
            default:
                x = 1394f;
                width = 102f;
                return;
        }
    }

    private void DrawLivehousePerformer()
    {
        if (livehousePerformerTexture == null)
        {
            livehousePerformerTexture =
                LoadBundledTexture(LivehousePerformerResource);
            ConfigureBundledTexture(livehousePerformerTexture);
        }
        if (livehousePerformerTexture == null) return;
        EnsureLivehousePerformerPosition();

        var animationTime = livehouseAudioSource != null &&
                            livehouseAudioSource.isPlaying
            ? livehouseAudioSource.time
            : Time.unscaledTime;
        var frame = Mathf.FloorToInt(animationTime * 2.4f) % 2;
        var reactionAge = Time.unscaledTime - livehouseFeedbackStartedAt;
        if (reactionAge >= 0f && reactionAge <= .42f)
            frame = livehouseFeedbackJudgement == LivehouseJudgement.Miss
                ? 3 : 2;
        if (livehousePerformancePaused) frame = 0;

        var bob = livehousePerformancePaused ? 0f :
            Mathf.Sin(animationTime * 4.8f) * 1.8f;
        var body = new Rect(livehousePerformerPosition.x,
            livehousePerformerPosition.y + bob, 170f, 340f);
        GUI.color = livehouseCountdownActive
            ? new Color(.86f, .88f, .96f, .94f)
            : Color.white;
        GUI.DrawTextureWithTexCoords(body, livehousePerformerTexture,
            new Rect(frame * .25f, 0f, .25f, 1f), true);
        GUI.color = Color.white;
    }

    private void EnsureLivehousePerformerPosition()
    {
        if (livehousePerformerPositionLoaded) return;
        livehousePerformerPosition = new Vector2(
            PlayerPrefs.GetFloat(LivehousePerformerXKey, 604f),
            PlayerPrefs.GetFloat(LivehousePerformerYKey, 405f));
        livehousePerformerPosition = ClampLivehousePerformerPosition(
            livehousePerformerPosition);
        livehousePerformerPositionLoaded = true;
    }

    private static Vector2 ClampLivehousePerformerPosition(
        Vector2 position)
    {
        return new Vector2(Mathf.Clamp(position.x, 0f, 1010f),
            Mathf.Clamp(position.y, 0f, 420f));
    }

    private void DrawLivehouseAudienceMember(float x, float y, float phase,
        AudienceReactionState state, bool jacket)
    {
        var time = livehousePerformancePaused
            ? livehouseAudioSource == null ? 0f : livehouseAudioSource.time
            : Time.unscaledTime;
        var idleBob = state == AudienceReactionState.Bored
            ? 0f : Mathf.Sin(time * (state == AudienceReactionState.Cheer
                ? 6.2f : 2.1f) + phase) *
                (state == AudienceReactionState.Cheer ? 7f : 2f);
        var sway = state == AudienceReactionState.Bored
            ? 0f : Mathf.Sin(time * 1.8f + phase) *
                (state == AudienceReactionState.Cheer ? 8f : 3f);
        var baseColor = jacket
            ? new Color(.10f, .13f, .20f, .97f)
            : new Color(.16f, .075f, .12f, .97f);
        var edgeColor = state == AudienceReactionState.Cheer
            ? new Color(1f, .33f, .58f, .92f)
            : state == AudienceReactionState.Bored
                ? new Color(.32f, .36f, .48f, .82f)
                : new Color(.56f, .25f, .48f, .74f);
        var headY = y + idleBob;

        GUI.color = baseColor;
        GUI.DrawTexture(new Rect(x - 13f + sway, headY, 34f, 35f),
            whiteTexture);
        GUI.DrawTexture(new Rect(x - 22f + sway, headY + 34f, 52f, 77f),
            whiteTexture);
        GUI.DrawTexture(new Rect(x - 18f + sway, headY + 108f, 20f, 48f),
            whiteTexture);
        GUI.DrawTexture(new Rect(x + 10f + sway, headY + 108f, 20f, 48f),
            whiteTexture);

        if (state == AudienceReactionState.Cheer)
        {
            var wave = Mathf.Sin(time * 7.4f + phase) * 8f;
            GUI.DrawTexture(new Rect(x - 39f + sway, headY + 25f - wave,
                15f, 67f), whiteTexture);
            GUI.DrawTexture(new Rect(x + 31f + sway, headY + 18f + wave,
                15f, 72f), whiteTexture);
            GUI.color = edgeColor;
            GUI.DrawTexture(new Rect(x - 40f + sway, headY + 20f - wave,
                17f, 9f), whiteTexture);
            GUI.DrawTexture(new Rect(x + 30f + sway, headY + 13f + wave,
                17f, 9f), whiteTexture);
        }
        else if (state == AudienceReactionState.Bored)
        {
            GUI.DrawTexture(new Rect(x - 32f, headY + 47f, 14f, 55f),
                whiteTexture);
            GUI.DrawTexture(new Rect(x + 27f, headY + 47f, 14f, 55f),
                whiteTexture);
            GUI.color = beatIce;
            GUI.DrawTexture(new Rect(x + 28f, headY + 72f, 19f, 27f),
                whiteTexture);
            GUI.color = new Color(.75f, .92f, 1f, .88f);
            GUI.DrawTexture(new Rect(x + 31f, headY + 75f, 13f, 19f),
                whiteTexture);
        }
        else
        {
            GUI.DrawTexture(new Rect(x - 34f + sway, headY + 43f,
                14f, 59f), whiteTexture);
            GUI.DrawTexture(new Rect(x + 29f + sway, headY + 43f,
                14f, 59f), whiteTexture);
        }

        GUI.color = edgeColor;
        GUI.DrawTexture(new Rect(x - 13f + sway, headY, 34f, 4f),
            whiteTexture);
        GUI.DrawTexture(new Rect(x - 22f + sway, headY + 34f, 52f, 4f),
            whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawLivehouseCrowdComments()
    {
        if (!livehousePerformanceStarted || livehouseCountdownActive ||
            livehousePerformanceFinished || livehouseUpgradeOpen ||
            livehouseCrowdComments.Count == 0) return;

        var latest = livehouseCrowdComments[
            livehouseCrowdComments.Count - 1];
        var audienceIndex = Mathf.Clamp(latest.audienceIndex, 0,
            livehouseAudiencePositions.Length - 1);
        var audienceVariant = LivehouseAudienceVariantOrder[
            audienceIndex % LivehouseAudienceVariantOrder.Length];
        var audience = LivehouseAudienceBody(audienceIndex, audienceVariant);
        const float width = 430f;
        var center = audience.center.x + latest.offset.x;
        var line = new Rect(
            Mathf.Clamp(center - width * .5f, 8f, 1172f - width),
            Mathf.Clamp(audience.y - 48f + latest.offset.y,
                112f, 642f), width, 32f);
        var style = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        var content = new GUIContent(latest.text);
        while (style.fontSize > 10 && style.CalcSize(content).x > line.width)
            style.fontSize--;
        GUI.color = Color.white;
        var shadowStyle = new GUIStyle(style);
        shadowStyle.normal.textColor = new Color(0f, 0f, 0f, .9f);
        GUI.Label(new Rect(line.x + 2f, line.y + 2f,
            line.width, line.height), content, shadowStyle);
        style.normal.textColor = Color.white;
        GUI.Label(line, content, style);
        GUI.color = Color.white;
    }

    private void DrawLivehouseCountdown()
    {
        var seconds = Mathf.Clamp(Mathf.CeilToInt(
            livehouseCountdownEndsAt - Time.unscaledTime), 1,
            Mathf.RoundToInt(LivehouseCountdownDuration));

        GUI.color = new Color(.002f, .001f, .008f, .64f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        var panel = new Rect(420f, 180f, 340f, 326f);
        GUI.color = new Color(.012f, .008f, .026f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = beatRose;
        DrawLivehousePixelFrame(panel, 3f);

        var readyStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 22,
            fontStyle = FontStyle.Bold
        };
        readyStyle.normal.textColor = beatIce;
        var numberStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 112,
            fontStyle = FontStyle.Bold
        };
        numberStyle.normal.textColor = new Color(1f, .30f, .62f);
        var hintStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        hintStyle.normal.textColor = new Color(.80f, .77f, .88f);

        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 25f,
            panel.width - 40f, 42f),
            SettingsText("准备登台", "GET READY"), readyStyle);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 66f,
            panel.width - 40f, 164f), seconds.ToString(), numberStyle);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 240f,
            panel.width - 40f, 44f),
            SettingsText("跟着节奏按方向键", "FOLLOW THE ARROW KEYS"),
            hintStyle);
        GUI.color = Color.white;
    }

    private void DrawLivehousePausedOverlay()
    {
        GUI.color = new Color(0f, 0f, 0f, .45f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        var style = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 38,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(300f, 325f, 580f, 70f),
            SettingsText("演出暂停", "SET PAUSED"), style);
    }

    private void DrawLivehouseResult(MusicFileData song)
    {
        if (livehouseGameplay == null) return;
        GUI.color = new Color(.002f, .001f, .008f, .76f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        var panel = new Rect(332f, 114f, 516f, 530f);
        GUI.color = new Color(.012f, .008f, .024f, .995f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = beatRose;
        DrawLivehousePixelFrame(panel, 3f);

        var title = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 32,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 24f,
            panel.width - 40f, 50f), "LIVE RESULT", title);
        var songName = song == null || string.IsNullOrWhiteSpace(song.displayName)
            ? SettingsText("未知作品", "UNKNOWN TRACK") : song.displayName;
        var subtitle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            clipping = TextClipping.Clip
        };
        subtitle.normal.textColor = new Color(.70f, .66f, .78f);
        GUI.Label(new Rect(panel.x + 38f, panel.y + 72f,
            panel.width - 76f, 24f), songName, subtitle);

        DrawLivehouseResultRow(panel.y + 118f,
            SettingsText("得分", "SCORE"),
            livehouseGameplay.Score.ToString("000000"), beatRose);
        DrawLivehouseResultRow(panel.y + 176f, "PERFECT",
            livehouseGameplay.PerfectCount.ToString(),
            new Color(1f, .73f, .25f));
        DrawLivehouseResultRow(panel.y + 224f, "GOOD",
            livehouseGameplay.GoodCount.ToString(), beatIce);
        DrawLivehouseResultRow(panel.y + 272f, "MISS",
            livehouseGameplay.MissCount.ToString(), warning);
        DrawLivehouseResultRow(panel.y + 320f,
            SettingsText("最高连击", "MAX FLOW"),
            $"x{livehouseGameplay.MaxCombo}", acid);
        DrawLivehouseResultRow(panel.y + 368f,
            SettingsText("演出收入", "SHOW REWARD"),
            $"¥{livehouseLastPerformanceIncome}  ·  +{livehouseLastPerformanceFans} FANS",
            new Color(1f, .72f, .25f));

        var replay = new Rect(panel.x + 38f, panel.yMax - 82f, 202f, 48f);
        var exit = new Rect(panel.xMax - 240f, panel.yMax - 82f, 202f, 48f);
        DrawLivehouseButtonFace(replay,
            SettingsText("再演一次", "PLAY AGAIN"), beatRose,
            replay.Contains(Event.current.mousePosition));
        DrawLivehouseButtonFace(exit,
            SettingsText("返回录音室", "BACK TO STUDIO"), beatIce,
            exit.Contains(Event.current.mousePosition));
        UseHandCursor(replay);
        UseHandCursor(exit);
        if (UiButton(replay, GUIContent.none, GUIStyle.none))
            ToggleLivehousePerformance();
        if (UiButton(exit, GUIContent.none, GUIStyle.none))
            ExitLivehouse();
        GUI.color = Color.white;
    }

    private void DrawLivehouseResultRow(float y, string label, string value,
        Color accent)
    {
        var row = new Rect(378f, y, 424f, 42f);
        GUI.color = new Color(.035f, .026f, .052f, .96f);
        GUI.DrawTexture(row, whiteTexture);
        GUI.color = accent;
        GUI.DrawTexture(new Rect(row.x, row.y, 4f, row.height), whiteTexture);
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        labelStyle.normal.textColor = new Color(.78f, .74f, .84f);
        var valueStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 21,
            fontStyle = FontStyle.Bold
        };
        valueStyle.normal.textColor = accent;
        GUI.color = Color.white;
        GUI.Label(new Rect(row.x + 18f, row.y, 220f, row.height), label,
            labelStyle);
        GUI.Label(new Rect(row.x + 220f, row.y, row.width - 238f,
            row.height), value, valueStyle);
    }

    private void DrawLivehouseNowPlaying(MusicFileData song)
    {
        var panel = new Rect(20f, 18f, 520f, 92f);
        DrawLivehouseHudPanel(panel, beatRose);

        var cover = new Rect(panel.x + 9f, panel.y + 8f, 76f, 76f);
        GUI.color = new Color(.10f, .07f, .13f, 1f);
        GUI.DrawTexture(cover, whiteTexture);
        if (!DrawMusicFileAlbumCover(cover, song))
        {
            var fallback = new GUIStyle(phoneHeaderStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 30,
                fontStyle = FontStyle.Bold
            };
            fallback.normal.textColor = beatRose;
            GUI.color = Color.white;
            GUI.Label(cover, "M", fallback);
        }
        GUI.color = new Color(.72f, .70f, .78f, .80f);
        DrawLivehousePixelFrame(cover, 1f);
        GUI.color = Color.white;

        var liveStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            fontStyle = FontStyle.Bold
        };
        liveStyle.normal.textColor = new Color(1f, .30f, .55f, 1f);
        var state = livehousePerformanceFinished
            ? SettingsText("演出结束", "SET COMPLETE")
            : livehousePerformancePaused
                ? SettingsText("暂停", "PAUSED")
                : SettingsText("现场演出", "LIVE NOW");
        GUI.Label(new Rect(panel.x + 98f, panel.y + 7f,
            panel.width - 112f, 18f), $"LIVEHOUSE  //  {state}", liveStyle);

        var songName = song == null || string.IsNullOrWhiteSpace(song.displayName)
            ? SettingsText("未知作品", "UNKNOWN TRACK") : song.displayName;
        var nameStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 20,
            clipping = TextClipping.Clip
        };
        nameStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 98f, panel.y + 27f,
            panel.width - 112f, 30f), songName, nameStyle);

        var progress = LivehouseProgress();
        var track = new Rect(panel.x + 98f, panel.y + 67f,
            panel.width - 196f, 10f);
        GUI.color = new Color(.20f, .16f, .23f, .96f);
        GUI.DrawTexture(track, whiteTexture);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(track.x, track.y,
            track.width * progress, track.height), whiteTexture);
        var timeStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 9,
            fontStyle = FontStyle.Bold
        };
        timeStyle.normal.textColor = new Color(.70f, .71f, .78f);
        GUI.color = Color.white;
        GUI.Label(new Rect(track.xMax + 8f, panel.y + 59f, 82f, 24f),
            LivehouseTimeLabel(song), timeStyle);
    }

    private void DrawLivehouseHudPanel(Rect panel, Color accent)
    {
        GUI.color = new Color(.005f, .004f, .012f, .91f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(.30f, .31f, .37f, .78f);
        DrawLivehousePixelFrame(panel, 1f);
        GUI.color = new Color(accent.r, accent.g, accent.b, .76f);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2f),
            whiteTexture);
        GUI.color = Color.white;
    }

    private float LivehouseProgress()
    {
        if (!livehousePerformanceStarted) return 0f;
        if (livehousePerformanceDuration <= .01f)
            return livehousePerformanceFinished ? 1f : 0f;
        return Mathf.Clamp01(livehousePerformanceElapsed /
                             livehousePerformanceDuration);
    }

    private string LivehouseTimeLabel(MusicFileData song)
    {
        if (song == null || song.clip == null) return "--:--";
        var seconds = !livehousePerformanceStarted
            ? 0f : livehousePerformanceElapsed;
        var duration = livehousePerformanceDuration > .01f
            ? livehousePerformanceDuration : song.clip.length;
        return $"{TimeSpan.FromSeconds(seconds):mm\\:ss} / " +
               $"{TimeSpan.FromSeconds(duration):mm\\:ss}";
    }

    private void DrawLivehouseEvolutionDecor()
    {
        if (livehouseData == null) livehouseData = new LivehouseData();
        DrawLivehousePosterWall();
        GUI.color = Color.white;
    }

    private void DrawLivehousePosterWall()
    {
        var level = livehouseData == null ? 0 :
            Mathf.Clamp(livehouseData.posterWallLevel, 0, 3);
        if (level <= 0) return;
        EnsureLivehousePosterPositions();
        for (var index = 0; index < livehousePosterPositions.Length; index++)
        {
            if (LivehousePosterUnlockLevels[index] > level) continue;
            if (livehousePosterTextures[index] == null)
            {
                livehousePosterTextures[index] =
                    LoadBundledTexture(LivehousePosterResources[index]);
                ConfigureBundledTexture(livehousePosterTextures[index]);
            }
            if (livehousePosterTextures[index] == null) continue;

            var size = LivehousePosterSize(index);
            var body = new Rect(livehousePosterPositions[index], size);
            HandleLivehousePosterDrag(index, body);
            body = new Rect(livehousePosterPositions[index],
                LivehousePosterSize(index));
            if (index <= 2)
                DrawLivehousePosterWithAmbientLight(index, body,
                    livehousePosterTextures[index]);
            else
            {
                GUI.color = Color.white;
                GUI.DrawTexture(body, livehousePosterTextures[index],
                    ScaleMode.ScaleToFit, true);
            }
            DrawLivehousePosterDragHint(index, body);
        }
        GUI.color = Color.white;
    }

    private void DrawLivehousePosterWithAmbientLight(int index, Rect body,
        Texture2D texture)
    {
        // Let a little wall color through and shift bright paper toward the
        // venue's violet ambience instead of leaving pure white highlights.
        GUI.color = new Color(.86f, .78f, .94f, .94f);
        GUI.DrawTexture(body, texture, ScaleMode.ScaleToFit, true);

        // A low-opacity ambient wash lifts pure blacks and ties the print to
        // the purple room light. Combined opacity stays in the 15-30% range.
        GUI.color = new Color(.30f, .10f, .44f, .16f);
        GUI.DrawTexture(body, whiteTexture);
        GUI.color = new Color(.62f, .34f, .78f, .055f);
        GUI.DrawTexture(new Rect(body.x + body.width * .08f,
            body.y + body.height * .05f, body.width * .84f,
            body.height * .90f), whiteTexture);

        // Match the scene's fixed CRT scanlines without making the poster
        // look like a separate animated screen.
        GUI.color = new Color(.025f, .008f, .035f, .075f);
        for (var y = body.y + 2f; y < body.yMax; y += 4f)
            GUI.DrawTexture(new Rect(body.x, y, body.width, 1f),
                whiteTexture);

        // Stable one-pixel print grain keeps the treatment subtle and avoids
        // flicker while the scene is running.
        for (var grain = 0; grain < 18; grain++)
        {
            var seed = LivehouseStickerHash(index * 53 + grain, 181);
            var x = body.x + 3f + seed % Mathf.Max(1,
                Mathf.RoundToInt(body.width - 6f));
            var y = body.y + 3f + seed / 17 % Mathf.Max(1,
                Mathf.RoundToInt(body.height - 6f));
            GUI.color = grain % 3 == 0
                ? new Color(.70f, .40f, .86f, .10f)
                : new Color(.015f, .006f, .025f, .12f);
            GUI.DrawTexture(new Rect(x, y, grain % 4 == 0 ? 2f : 1f,
                1f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void EnsureLivehousePosterPositions()
    {
        if (!livehousePosterScalesLoaded)
        {
            for (var index = 0;
                 index < livehousePosterScales.Length; index++)
                livehousePosterScales[index] = Mathf.Clamp(
                    PlayerPrefs.GetFloat(LivehousePosterScaleKeys[index], 1f),
                    .55f, 2.25f);
            livehousePosterScalesLoaded = true;
        }
        if (livehousePosterPositionsLoaded && PlayerPrefs.GetInt(
                LivehousePosterLayoutVersionKey, 0) >=
            LivehousePosterLayoutVersion) return;
        var defaults = new[]
        {
            new Vector2(874f, 148f),
            new Vector2(970f, 151f),
            new Vector2(779f, 149f),
            new Vector2(704f, 178f),
            new Vector2(1038f, 318f),
            new Vector2(920f, 326f),
            new Vector2(1080f, 160f)
        };
        var useSavedLayout = PlayerPrefs.GetInt(
            LivehousePosterLayoutVersionKey, 0) >=
                             LivehousePosterLayoutVersion;
        for (var index = 0; index < livehousePosterPositions.Length; index++)
        {
            livehousePosterPositions[index] = ClampLivehousePosterPosition(
                index, useSavedLayout ? new Vector2(
                    PlayerPrefs.GetFloat(LivehousePosterXKeys[index],
                        defaults[index].x),
                    PlayerPrefs.GetFloat(LivehousePosterYKeys[index],
                        defaults[index].y)) : defaults[index]);
        }
        if (!useSavedLayout)
        {
            PlayerPrefs.SetInt(LivehousePosterLayoutVersionKey,
                LivehousePosterLayoutVersion);
            for (var index = 0;
                 index < livehousePosterPositions.Length; index++)
            {
                PlayerPrefs.SetFloat(LivehousePosterXKeys[index],
                    livehousePosterPositions[index].x);
                PlayerPrefs.SetFloat(LivehousePosterYKeys[index],
                    livehousePosterPositions[index].y);
            }
            PlayerPrefs.Save();
        }
        livehousePosterPositionsLoaded = true;
    }

    private void HandleLivehousePosterDrag(int index, Rect body)
    {
        if (livehousePerformanceFinished || livehouseUpgradeOpen ||
            Event.current == null) return;
        var current = Event.current;
        var resizeHandle = LivehousePosterResizeHandle(body);
        if (body.Contains(current.mousePosition) ||
            resizeHandle.Contains(current.mousePosition))
            UseHandCursor(body);

        if (current.type == EventType.MouseDown && current.button == 0 &&
            resizeHandle.Contains(current.mousePosition))
        {
            livehousePosterResizingIndex = index;
            livehousePosterDraggingIndex = -1;
            livehousePosterDragStartPointer = current.mousePosition;
            livehousePosterResizeStartScale = livehousePosterScales[index];
            current.Use();
            return;
        }

        if (current.type == EventType.MouseDrag && current.button == 0 &&
            livehousePosterResizingIndex == index)
        {
            var baseSize = LivehousePosterBaseSize(index);
            var pointerDelta = current.mousePosition -
                               livehousePosterDragStartPointer;
            var scaleDelta = (pointerDelta.x / baseSize.x +
                              pointerDelta.y / baseSize.y) * .5f;
            livehousePosterScales[index] = Mathf.Clamp(
                livehousePosterResizeStartScale + scaleDelta, .55f, 2.25f);
            livehousePosterPositions[index] = ClampLivehousePosterPosition(
                index, livehousePosterPositions[index]);
            current.Use();
            return;
        }

        if (current.type == EventType.MouseUp && current.button == 0 &&
            livehousePosterResizingIndex == index)
        {
            livehousePosterResizingIndex = -1;
            SaveLivehousePosterTransform(index);
            status = SettingsText("墙面装饰大小已保存",
                "WALL DECOR SIZE SAVED");
            current.Use();
            return;
        }

        if (current.type == EventType.MouseDown && current.button == 0 &&
            body.Contains(current.mousePosition))
        {
            livehousePosterDraggingIndex = index;
            livehousePosterDragStartPointer = current.mousePosition;
            livehousePosterDragStartPosition =
                livehousePosterPositions[index];
            current.Use();
            return;
        }
        if (current.type == EventType.MouseDrag && current.button == 0 &&
            livehousePosterDraggingIndex == index)
        {
            livehousePosterPositions[index] = ClampLivehousePosterPosition(
                index, livehousePosterDragStartPosition +
                current.mousePosition - livehousePosterDragStartPointer);
            current.Use();
            return;
        }
        if (current.type == EventType.MouseUp && current.button == 0 &&
            livehousePosterDraggingIndex == index)
        {
            livehousePosterDraggingIndex = -1;
            SaveLivehousePosterTransform(index);
            status = SettingsText("墙面装饰位置已保存",
                "WALL DECOR POSITION SAVED");
            current.Use();
        }
    }

    private void SaveLivehousePosterTransform(int index)
    {
        PlayerPrefs.SetFloat(LivehousePosterXKeys[index],
            livehousePosterPositions[index].x);
        PlayerPrefs.SetFloat(LivehousePosterYKeys[index],
            livehousePosterPositions[index].y);
        PlayerPrefs.SetFloat(LivehousePosterScaleKeys[index],
            livehousePosterScales[index]);
        PlayerPrefs.Save();
    }

    private Vector2 LivehousePosterSize(int index)
    {
        var scale = livehousePosterScalesLoaded
            ? livehousePosterScales[index] : 1f;
        return LivehousePosterBaseSize(index) * scale;
    }

    private static Vector2 LivehousePosterBaseSize(int index)
    {
        switch (index)
        {
            case 0: return new Vector2(80f, 104f);
            case 1: return new Vector2(71f, 104f);
            case 2: return new Vector2(77f, 104f);
            case 3: return new Vector2(72f, 81f);
            case 4: return new Vector2(76f, 81f);
            case 5: return new Vector2(72f, 82f);
            case 6: return new Vector2(78f, 88f);
            default: return new Vector2(80f, 104f);
        }
    }

    private Vector2 ClampLivehousePosterPosition(int index,
        Vector2 position)
    {
        var size = LivehousePosterSize(index);
        return new Vector2(Mathf.Clamp(position.x, 0f, 1180f - size.x),
            Mathf.Clamp(position.y, 110f, 674f - size.y));
    }

    private void DrawLivehousePosterDragHint(int index, Rect body)
    {
        var handle = LivehousePosterResizeHandle(body);
        var hovered = !livehousePerformanceFinished &&
                      !livehouseUpgradeOpen &&
                      (body.Contains(Event.current.mousePosition) ||
                       handle.Contains(Event.current.mousePosition));
        if (!hovered && livehousePosterDraggingIndex != index &&
            livehousePosterResizingIndex != index) return;
        var hint = new Rect(body.x - 7f, body.y - 21f,
            Mathf.Max(body.width + 14f, 142f), 19f);
        GUI.color = new Color(0f, 0f, 0f, .80f);
        GUI.DrawTexture(hint, whiteTexture);
        var style = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = beatIce;
        GUI.color = Color.white;
        GUI.Label(hint, SettingsText("拖动移动 · 右下角缩放",
            "DRAG · RESIZE AT CORNER"), style);

        GUI.color = new Color(0f, 0f, 0f, .88f);
        GUI.DrawTexture(new Rect(handle.x - 2f, handle.y - 2f,
            handle.width + 4f, handle.height + 4f), whiteTexture);
        GUI.color = livehousePosterResizingIndex == index
            ? beatRose : beatIce;
        GUI.DrawTexture(handle, whiteTexture);
        GUI.color = Color.white;
    }

    private static Rect LivehousePosterResizeHandle(Rect body)
    {
        return new Rect(body.xMax - 7f, body.yMax - 7f, 14f, 14f);
    }

    private void OpenLivehouseUpgradePanel()
    {
        if (livehouseCountdownActive || livehouseUpgradeOpen) return;
        livehouseUpgradeResumeAfterClose = livehouseAudioSource != null &&
            livehouseAudioSource.isPlaying && !livehousePerformancePaused;
        if (livehouseUpgradeResumeAfterClose)
        {
            livehouseAudioSource.Pause();
            PauseLivehouseCrowdAudio(true);
            livehousePerformancePaused = true;
        }
        livehouseUpgradeFeedback = "";
        livehouseUpgradeOpen = true;
    }

    private void CloseLivehouseUpgradePanel()
    {
        livehouseUpgradeOpen = false;
        if (livehouseUpgradeResumeAfterClose && livehouseAudioSource != null &&
            livehousePerformanceStarted && !livehousePerformanceFinished)
        {
            livehouseAudioSource.UnPause();
            PauseLivehouseCrowdAudio(false);
            livehousePerformancePaused = false;
        }
        livehouseUpgradeResumeAfterClose = false;
    }

    private void DrawLivehouseUpgradePanel()
    {
        if (livehouseData == null) livehouseData = new LivehouseData();
        GUI.color = new Color(0f, 0f, 0f, .72f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        var panel = new Rect(145f, 66f, 890f, 624f);
        GUI.color = new Color(.010f, .007f, .020f, .995f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(1f, .72f, .25f);
        DrawLivehousePixelFrame(panel, 3f);
        GUI.color = Color.white;

        var title = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 27,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 28f, panel.y + 16f, 510f, 38f),
            SettingsText("LIVEHOUSE // 场地成长",
                "LIVEHOUSE // VENUE EVOLUTION"), title);
        var balanceStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        balanceStyle.normal.textColor = beatIce;
        GUI.Label(new Rect(panel.x + 525f, panel.y + 18f, 290f, 34f),
            SettingsText($"余额 ¥{cash:N0}  ·  粉丝 {fans:N0}",
                $"BALANCE ¥{cash:N0}  ·  FANS {fans:N0}"), balanceStyle);

        var close = new Rect(panel.xMax - 50f, panel.y + 14f, 34f, 34f);
        DrawLivehouseButtonFace(close, "×", warning,
            close.Contains(Event.current.mousePosition));
        UseHandCursor(close);
        if (UiButton(close, GUIContent.none, GUIStyle.none))
        {
            CloseLivehouseUpgradePanel();
            return;
        }

        GUI.color = new Color(1f, .72f, .25f, .65f);
        GUI.DrawTexture(new Rect(panel.x, panel.y + 64f,
            panel.width, 2f), whiteTexture);
        DrawLivehouseUpgradeRow(new Rect(panel.x + 24f, panel.y + 82f,
            panel.width - 48f, 132f), LivehouseUpgradeType.Stage);
        DrawLivehouseUpgradeRow(new Rect(panel.x + 24f, panel.y + 224f,
            panel.width - 48f, 132f), LivehouseUpgradeType.Lighting);
        DrawLivehouseUpgradeRow(new Rect(panel.x + 24f, panel.y + 366f,
            panel.width - 48f, 132f), LivehouseUpgradeType.PosterWall);

        var footerStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11,
            fontStyle = FontStyle.Bold
        };
        footerStyle.normal.textColor = string.IsNullOrEmpty(
            livehouseUpgradeFeedback)
            ? new Color(.68f, .64f, .75f) : new Color(1f, .77f, .32f);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 30f, panel.yMax - 101f,
            panel.width - 60f, 32f), string.IsNullOrEmpty(
            livehouseUpgradeFeedback)
                ? SettingsText("升级会立即改变当前场地，并自动保存。",
                    "UPGRADES CHANGE THIS VENUE IMMEDIATELY AND AUTO-SAVE.")
                : livehouseUpgradeFeedback, footerStyle);

        var done = new Rect(panel.x + 278f, panel.yMax - 62f, 334f, 42f);
        DrawLivehouseButtonFace(done,
            SettingsText("完成布置", "DONE"), beatRose,
            done.Contains(Event.current.mousePosition));
        UseHandCursor(done);
        if (UiButton(done, GUIContent.none, GUIStyle.none))
            CloseLivehouseUpgradePanel();
        GUI.color = Color.white;
    }

    private void DrawLivehouseUpgradeRow(Rect row,
        LivehouseUpgradeType type)
    {
        var level = livehouseData.Level(type);
        var maxed = level >= LivehouseUpgradeManager.CurrentMaxLevel;
        var targetLevel = Mathf.Min(
            LivehouseUpgradeManager.CurrentMaxLevel, level + 1);
        var cost = LivehouseUpgradeManager.Cost(type, level);
        var fanRequirement = LivehouseUpgradeManager.FanRequirement(type,
            targetLevel);
        var storyRequired = LivehouseUpgradeManager.StoryRequired(type,
            targetLevel);
        var requirementsMet = !maxed && cash >= cost &&
            fans >= fanRequirement &&
            (!storyRequired || internetDistrictStoryUnlocked);
        var accent = type == LivehouseUpgradeType.Stage ? beatRose :
            type == LivehouseUpgradeType.Lighting ? beatIce :
            new Color(1f, .72f, .25f);

        GUI.color = new Color(.027f, .020f, .040f, .98f);
        GUI.DrawTexture(row, whiteTexture);
        GUI.color = accent;
        GUI.DrawTexture(new Rect(row.x, row.y, 5f, row.height), whiteTexture);

        var heading = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 18,
            fontStyle = FontStyle.Bold
        };
        heading.normal.textColor = Color.white;
        var typeName = LivehouseUpgradeTypeName(type);
        GUI.color = Color.white;
        GUI.Label(new Rect(row.x + 20f, row.y + 10f, 290f, 30f),
            $"{typeName}  //  LV{level}", heading);

        var nextStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            fontStyle = FontStyle.Bold
        };
        nextStyle.normal.textColor = accent;
        var installed = type == LivehouseUpgradeType.Lighting && maxed;
        GUI.Label(new Rect(row.x + 20f, row.y + 42f, 410f, 22f),
            installed ? SettingsText("✓ 已安装", "✓ INSTALLED") :
            maxed ? SettingsText("已完成最高级改造", "MAXIMUM UPGRADE") :
            SettingsText($"下一级：{LivehouseUpgradeName(type, targetLevel)}",
                $"NEXT: {LivehouseUpgradeName(type, targetLevel)}"),
            nextStyle);

        var description = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 10,
            wordWrap = true
        };
        description.normal.textColor = new Color(.76f, .72f, .82f);
        GUI.Label(new Rect(row.x + 20f, row.y + 66f, 525f, 45f),
            LivehouseUpgradeDescription(type, maxed ? level : targetLevel),
            description);

        var requirement = maxed
            ? installed ? SettingsText("✓ 已安装", "✓ INSTALLED") :
                $"LV{level} / MAX" :
            LivehouseUpgradeRequirementText(type, targetLevel, cost);
        var requirementStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        requirementStyle.normal.textColor = requirementsMet || maxed
            ? new Color(.64f, .92f, .72f) : warning;
        GUI.Label(new Rect(row.x + 548f, row.y + 17f, 122f, 50f),
            requirement, requirementStyle);

        var buy = new Rect(row.xMax - 150f, row.y + 72f, 128f, 42f);
        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && requirementsMet;
        DrawLivehouseButtonFace(buy, installed
                ? SettingsText("✓ 已安装", "✓ INSTALLED")
                : maxed ? "MAX" : $"¥{cost:N0}",
            accent, requirementsMet &&
            buy.Contains(Event.current.mousePosition));
        if (requirementsMet) UseHandCursor(buy);
        if (UiButton(buy, GUIContent.none, GUIStyle.none))
            BuyLivehouseUpgrade(type);
        GUI.enabled = wasEnabled;
        GUI.color = Color.white;
    }

    private void BuyLivehouseUpgrade(LivehouseUpgradeType type)
    {
        if (!LivehouseUpgradeManager.BuyUpgrade(type, livehouseData,
                ref cash, fans, internetDistrictStoryUnlocked,
                out var failure))
        {
            livehouseUpgradeFeedback = failure ==
                LivehouseUpgradeFailure.NotEnoughFans
                ? SettingsText("粉丝数量还不够。", "NOT ENOUGH FANS YET.")
                : failure == LivehouseUpgradeFailure.StoryLocked
                    ? SettingsText("先完成关键剧情。",
                        "COMPLETE THE KEY STORY FIRST.")
                    : SettingsText("资金不足。", "NOT ENOUGH CASH.");
            return;
        }

        SaveCareerProgress();
        livehouseUpgradeFeedback = type == LivehouseUpgradeType.Stage
            ? SettingsText("等等……这里真的不一样了。",
                "WAIT... THIS PLACE LOOKS DIFFERENT.")
            : type == LivehouseUpgradeType.Lighting
                ? SettingsText("灯亮起来了，气氛也回来了。",
                    "THE LIGHTS CHANGED THE WHOLE ROOM.")
                : SettingsText("这面墙开始记住我们的故事。",
                    "THIS WALL IS STARTING TO REMEMBER US.");
    }

    private static string LivehouseUpgradeTypeName(
        LivehouseUpgradeType type)
    {
        switch (type)
        {
            case LivehouseUpgradeType.Stage: return "STAGE / 舞台";
            case LivehouseUpgradeType.Lighting:
                return "STAGE LIGHTS / 舞台灯光";
            default: return "POSTER WALL / 海报墙";
        }
    }

    private string LivehouseUpgradeName(LivehouseUpgradeType type, int level)
    {
        if (type == LivehouseUpgradeType.Stage)
            return level == 1 ? "SMALL UNDERGROUND STAGE" :
                level == 2 ? "PROFESSIONAL STAGE" : "LEGENDARY STAGE";
        if (type == LivehouseUpgradeType.Lighting)
            return level == 1 ? "COLOR LIGHTS" :
                level == 2 ? "MOVING LIGHTS" : "LASER SHOW";
        return level == 1 ? SettingsText("海报与贴纸", "POSTER & STICKER") :
            level == 2 ? SettingsText("历史装饰墙", "HISTORY WALL") :
            "LEGEND WALL";
    }

    private string LivehouseUpgradeDescription(LivehouseUpgradeType type,
        int level)
    {
        if (type == LivehouseUpgradeType.Stage)
            return level == 1
                ? SettingsText("黑色背景布、新音箱和小型灯架。演出收入 +10%。",
                    "BLACK BACKDROP, NEW SPEAKERS AND A SMALL TRUSS. +10% SHOW INCOME.")
                : level == 2
                    ? SettingsText("LED 屏幕、多色设备和烟雾机。",
                        "LED SCREEN, PROFESSIONAL GEAR AND A SMOKE MACHINE.")
                    : SettingsText("巨型 Logo、专业舞台与摄像设备。",
                        "GIANT LOGO, PRO STAGE GEAR AND CAMERAS.");
        if (type == LivehouseUpgradeType.Lighting)
            return level == 1
                ? SettingsText("解锁红、蓝、紫三色动态灯光，提升现场氛围。",
                    "UNLOCKS DYNAMIC RED, BLUE AND PURPLE LIGHTS TO LIFT THE SHOW.")
                : level == 2
                    ? SettingsText("灯光开始扫过舞台并跟随节奏。",
                        "MOVING LIGHTS SWEEP ACROSS THE STAGE.")
                    : SettingsText("加入大型演出的动态激光效果。",
                        "ADDS A FULL LASER SHOW FOR BIG SETS.");
        return level == 1
            ? SettingsText("墙上出现 1 张海报和 1 枚贴纸，共 2 件。",
                "ONE POSTER AND ONE STICKER APPEAR: 2 PIECES.")
            : level == 2
                ? SettingsText("新增海报、贴纸和留言，共 5 件。",
                    "MORE POSTERS, STICKERS AND A NOTE: 5 PIECES.")
                : SettingsText("凑齐 7 件可拖动墙面装饰，记录传奇时刻。",
                    "ALL 7 DRAGGABLE PIECES COMPLETE THE LEGEND WALL.");
    }

    private string LivehouseUpgradeRequirementText(
        LivehouseUpgradeType type, int targetLevel, int cost)
    {
        var fanRequirement = LivehouseUpgradeManager.FanRequirement(type,
            targetLevel);
        var text = $"¥{cost:N0}";
        if (fanRequirement > 0)
            text += SettingsText($"\n粉丝 {fanRequirement:N0}",
                $"\n{fanRequirement:N0} FANS");
        if (LivehouseUpgradeManager.StoryRequired(type, targetLevel))
            text += SettingsText("\n关键剧情", "\nKEY STORY");
        return text;
    }

    private void DrawLivehouseLightingOverlay()
    {
        var level = livehouseData == null ? 0 :
            livehouseData.lightingLevel;
        livehouseLightingController.Configure(level);
        var song = FindMusicFile(livehouseSelectedSongId);
        var bpm = song == null ? 120f : song.bpm;
        var combo = livehouseGameplay == null ? 0 :
            livehouseGameplay.Combo;
        var active = livehousePerformanceStarted &&
                     !livehouseCountdownActive &&
                     !livehousePerformanceFinished;
        livehouseLightingController.DrawOverlay(
            new Rect(0f, 0f, 1180f, 760f), whiteTexture,
            studioLampGlowTexture, livehousePerformanceElapsed,
            bpm, combo, livehouseHype, active);
    }

    private void DrawLivehouseButtonFace(Rect rect, string label,
        Color accent, bool hovered)
    {
        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), whiteTexture);
        GUI.color = hovered
            ? new Color(.075f, .045f, .085f, .98f)
            : new Color(.017f, .013f, .029f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accent;
        DrawLivehousePixelFrame(rect, hovered ? 3f : 2f);
        var style = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        style.normal.textColor = hovered ? Color.white : accent;
        GUI.color = Color.white;
        GUI.Label(rect, label, style);
    }

    private void DrawLivehousePixelFrame(Rect rect, float thickness)
    {
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness,
            rect.width, thickness), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y,
            thickness, rect.height), whiteTexture);
    }

    private void DrawLivehouseMicrophoneIcon(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x + 7f, rect.y, 10f, 13f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 4f, 14f, 7f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 9f, 3f, 7f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 18f, rect.y + 9f, 3f, 7f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 16f, 12f, 3f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 11f, rect.y + 18f, 3f, 7f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 25f, 13f, 3f),
            whiteTexture);
        GUI.color = Color.white;
    }
}
