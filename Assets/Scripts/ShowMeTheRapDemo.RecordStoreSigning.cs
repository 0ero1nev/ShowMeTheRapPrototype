using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int RecordStoreSigningEventCost = 1000;
    private const int RecordStoreSigningRoundCount = 3;
    private const float RecordStoreSigningPlayAreaSize = 520f;
    private const float RecordStoreSigningTimedReadyDuration = 2.75f;
    private const float RecordStoreSigningMemoryPreviewDuration = 3f;
    private const float RecordStoreSigningFirstTableBumpAt = 1.35f;
    private const float RecordStoreSigningTableBumpInterval = 2.15f;
    private const float RecordStoreSigningTableBumpDuration = .72f;
    private const float RecordStoreSigningAlbumDriftStartsAt = .55f;
    private const float RecordStoreSigningAlbumDriftSpeed = 105f;
    private const float RecordStoreSigningAlbumPullStartsAt = .75f;
    private const float RecordStoreSigningAlbumPullSpeed = 70f;
    private const float RecordStoreSigningFirstCameraFlashAt = 1.25f;
    private const float RecordStoreSigningCameraFlashInterval = 2.4f;
    private const float RecordStoreSigningReferenceHiddenDuration = .5f;
    private const string RecordStoreSigningBackdropResource =
        "UI/RecordStoreSigning/SigningTableBackground";
    private const string RecordStoreSigningHandsResource =
        "UI/RecordStoreSigning/SigningHandsOverlay";
    private static readonly bool RecordStoreSigningFixedGameplayTest = false;
    private const int RecordStoreSignatureGridSize = 16;
    private const int RecordStoreSignatureResampleCount = 64;
    private const float RecordStoreSignatureMinimumLength = .035f;
    [Serializable]
    private sealed class SignatureStroke
    {
        public List<Vector2> points = new List<Vector2>();

        public SignatureStroke Clone()
        {
            var copy = new SignatureStroke();
            if (points != null) copy.points.AddRange(points);
            return copy;
        }
    }

    [Serializable]
    private sealed class PlayerSignatureTemplate
    {
        public List<SignatureStroke> strokes = new List<SignatureStroke>();
        public Rect normalizedBounds;

        public PlayerSignatureTemplate Clone()
        {
            var copy = new PlayerSignatureTemplate
            {
                normalizedBounds = normalizedBounds
            };
            if (strokes != null)
                for (var index = 0; index < strokes.Count; index++)
                    if (strokes[index] != null)
                        copy.strokes.Add(strokes[index].Clone());
            return copy;
        }
    }

    private enum SignatureRequestType
    {
        Normal,
        Big,
        Small,
        BottomRight,
        TopLeft,
        RotateLeft,
        RotateRight,
        Vertical,
        AvoidFace,
        OneStroke,
        MemorySign,
        UpsideDown
    }

    private enum SigningDisruptionType
    {
        None,
        CrowdPush,
        TableBump,
        AlbumDrift,
        AlbumPull,
        CameraFlash,
        CrowdShake,
        TimePressure
    }

    private sealed class SigningRoundConfig
    {
        public SignatureRequestType request;
        public readonly List<SigningDisruptionType> disruptions =
            new List<SigningDisruptionType>();
        public float targetScale = 1f;
        public float targetRotation;
        public Vector2 targetPosition;
        public bool showReference = true;
        public bool allowClear = true;
        public bool oneStrokeOnly;
        public float timeLimit;
        public int crowdTextCount;
        public int crowdTextSeed;
    }

    private readonly List<SignatureStroke> recordStoreSignatureAttempt =
        new List<SignatureStroke>();
    private SignatureStroke recordStoreSigningActiveImGuiStroke;
    private bool recordStoreSigningImGuiDrawing;
    private RecordStoreSigningDrawingLayer recordStoreSigningDrawingLayer;
    private int recordStoreSigningRoundIndex;
    private SignatureRequestType recordStoreSigningChallenge;
    private float recordStoreSigningTargetScale = 1f;
    private float recordStoreSigningTargetRotation;
    private Vector2 recordStoreSigningTargetPosition;
    private readonly SigningRoundConfig[] recordStoreSigningRounds =
        new SigningRoundConfig[RecordStoreSigningRoundCount];
    private readonly int[] recordStoreSigningRoundScores =
        new int[RecordStoreSigningRoundCount];
    private readonly int[] recordStoreSigningStyleScores =
        new int[RecordStoreSigningRoundCount];
    private readonly int[] recordStoreSigningRequestScores =
        new int[RecordStoreSigningRoundCount];
    private readonly int[] recordStoreSigningSpeedScores =
        new int[RecordStoreSigningRoundCount];
    private bool recordStoreSigningRoundScoreShown;
    private float recordStoreSigningFlashUntil;
    private float recordStoreSigningReferenceHiddenUntil;
    private float recordStoreSigningRoundStartedAt;
    private float recordStoreSigningFirstStrokeAt;
    private float recordStoreSigningRoundSubmittedAt;
    private int recordStoreSigningLastBumpSfxCycle;
    private int recordStoreSigningLastFlashCycle;
    private bool recordStoreSigningFlashSfxPlayed;
    private bool recordStoreSigningSlideOutSfxPlayed;
    private AudioClip recordStoreSigningCrowdClip;
    private AudioClip recordStoreSigningCrowdLoopClip;
    private AudioClip recordStoreSigningShutterClip;
    private AudioClip recordStoreSigningMultiShutterClip;
    private AudioClip recordStoreSigningBoysCheerClip;
    private AudioClip recordStoreSigningGirlsScreamClip;
    private AudioClip recordStoreSigningMuffledLaughClip;
    private AudioSource recordStoreSigningCrowdLoopSource;
    private AudioSource recordStoreSigningPenLoopSource;
    private float recordStoreSigningAmbientVoiceAt;
    private float recordStoreSigningCheerAt;
    private float recordStoreSigningGirlScreamAt;
    private bool recordStoreSigningCheerPlayed;
    private bool recordStoreSigningGirlScreamPlayed;
    private AudioClip recordStoreSigningCashClip;
    private AudioClip recordStoreSigningSlideClip;
    private AudioClip recordStoreSigningBumpClip;
    private AudioClip recordStoreSigningPenClip;
    private Texture2D recordStoreSigningBackdropTexture;
    private Texture2D recordStoreSigningHandsTexture;
    private int recordStoreSigningResultSold;
    private int recordStoreSigningResultRevenue;
    private int recordStoreSigningResultFans;
    private int recordStoreSigningResultAverage;
    private float recordStoreSigningResultStartedAt;
    private bool recordStoreSigningConfirmationOpen;

    private bool RecordStoreSigningEventIsModalPage()
    {
        return recordStorePage == RecordStorePageSignatureCreate ||
               recordStorePage == RecordStorePageSigningEvent ||
               recordStorePage == RecordStorePageSigningResult;
    }

    private bool RecordStoreSigningEventUnlocked()
    {
        return true;
    }

    private bool RecordStoreSigningUnlockNoticePending()
    {
        return false;
    }

    private void UpdateRecordStoreSigningEventUnlock()
    {
        // Signing is available as soon as the record store is available.
        // Keep the legacy save fields for compatibility, but do not gate the
        // activity or show the old fan-count unlock notice.
        if (recordStoreAlbumLedger == null) return;
        recordStoreAlbumLedger.signingEventUnlocked = true;
        recordStoreAlbumLedger.signingEventUnlockNoticePending = false;
    }

    private void DrawRecordStoreSigningUnlockNotice()
    {
        GUI.color = new Color(.004f, .002f, .012f, .82f);
        GUI.DrawTexture(new Rect(0f, 60f, 1180f, 700f), whiteTexture);
        var card = new Rect(210f, 170f, 760f, 410f);
        DrawRecordStoreOverlayPanel(card, beatRose);

        var kicker = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 13,
            fontStyle = FontStyle.Bold
        };
        kicker.normal.textColor = acid;
        GUI.Label(new Rect(card.x + 30f, card.y + 25f,
            card.width - 60f, 24f),
            SettingsText("新营销活动已解锁", "NEW PROMO UNLOCKED"),
            kicker);

        var title = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 38,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = Color.white;
        GUI.Label(new Rect(card.x + 30f, card.y + 53f,
            card.width - 60f, 55f),
            SettingsText("店内签售", "IN-STORE SIGNING"), title);

        var body = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 16,
            wordWrap = true
        };
        body.normal.textColor = beatLavender;
        GUI.Label(new Rect(card.x + 72f, card.y + 126f,
            card.width - 144f, 180f), SettingsText(
            "老板：最近有人一直问你什么时候来店里。\n" +
            "玩家：问我干什么？\n" +
            "老板：签名。拍照。买唱片。你知道，粉丝会干的事。\n" +
            "玩家：听起来挺麻烦。\n" +
            "老板：所以场地费一千。",
            "OWNER: PEOPLE KEEP ASKING WHEN YOU'RE GONNA SHOW UP HERE.\n" +
            "PLAYER: FOR WHAT?\n" +
            "OWNER: SIGNATURES. PICTURES. RECORDS. FAN STUFF.\n" +
            "PLAYER: SOUNDS ANNOYING.\n" +
            "OWNER: THAT'S WHY IT COSTS A GRAND."), body);

        var okay = new Rect(card.center.x - 120f, card.yMax - 68f,
            240f, 44f);
        if (!UiButton(okay, SettingsText("知道了", "LET'S GO"),
                buttonStyle)) return;
        recordStoreAlbumLedger.signingEventUnlockNoticePending = false;
        SaveCareerProgress();
        PlayReleaseSfx(releaseTickClip, 1f, .34f);
    }

    private int RecordStoreSigningEventInventory()
    {
        if (recordStoreAlbumLedger?.albums == null) return 0;
        var total = 0;
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count;
             index++)
            total += RecordStoreAlbumStock(
                recordStoreAlbumLedger.albums[index]);
        return Mathf.Max(0, total);
    }

    private bool RecordStoreSigningCooldownReady()
    {
        return true;
    }

    private int RecordStoreSigningCooldownDaysRemaining()
    {
        return 0;
    }

    private void OpenRecordStoreSigningConfirmation()
    {
        UpdateRecordStoreSales();
        if (!RecordStoreSigningEventUnlocked() ||
            RecordStoreSigningEventInventory() <= 0 ||
            cash < RecordStoreSigningEventCost) return;
        recordStoreSigningConfirmationOpen = true;
        PlayReleaseSfx(releaseTickClip, 1.06f, .24f);
    }

    private void DrawRecordStoreSigningConfirmation()
    {
        GUI.color = new Color(.004f, .002f, .012f, .82f);
        GUI.DrawTexture(new Rect(0f, 60f, 1180f, 700f), whiteTexture);
        GUI.color = Color.white;

        var card = new Rect(310f, 188f, 560f, 386f);
        DrawRecordStoreOverlayPanel(card, beatRose);
        var title = RecordStoreSigningTitleStyle(28, Color.white,
            TextAnchor.MiddleCenter);
        GUI.Label(new Rect(card.x + 34f, card.y + 30f,
            card.width - 68f, 48f), SettingsText(
            "举办店内签售？", "HOST AN IN-STORE SIGNING?"), title);

        var body = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 17,
            wordWrap = true
        };
        body.normal.textColor = beatLavender;
        GUI.Label(new Rect(card.x + 60f, card.y + 88f,
            card.width - 120f, 40f), SettingsText(
            "场地、宣传、安保。", "SPACE, PROMO, SECURITY."), body);

        var details = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        details.normal.textColor = acid;
        GUI.Label(new Rect(card.x + 70f, card.y + 151f,
            card.width - 140f, 72f), SettingsText(
            $"费用：¥{RecordStoreSigningEventCost}\n库存：{RecordStoreSigningEventInventory()} 张",
            $"COST: ${RecordStoreSigningEventCost}\nSTOCK: {RecordStoreSigningEventInventory()}"),
            details);

        var host = new Rect(card.x + 54f, card.yMax - 82f, 214f, 48f);
        if (UiButton(host, SettingsText("举办", "HOST IT"), buttonStyle))
            BeginRecordStoreSigningEvent();
        var cancel = new Rect(card.xMax - 268f, card.yMax - 82f,
            214f, 48f);
        if (!UiButton(cancel, SettingsText("算了", "NOT NOW"),
                buttonStyle)) return;
        recordStoreSigningConfirmationOpen = false;
        PlayReleaseSfx(releaseTickClip, .92f, .18f);
    }

    private void BeginRecordStoreSigningEvent()
    {
        if (RecordStoreSigningEventIsModalPage()) return;
        UpdateRecordStoreSales();
        if (!RecordStoreSigningEventUnlocked() ||
            RecordStoreSigningEventInventory() <= 0 ||
            cash < RecordStoreSigningEventCost) return;

        recordStoreSigningConfirmationOpen = false;
        cash -= RecordStoreSigningEventCost;
        var latestSigningAlbum = LatestRecordStoreAlbum();
        recordStoreAlbumLedger.lastSigningAlbumId =
            latestSigningAlbum == null ? "" : latestSigningAlbum.id ?? "";
        recordStoreSigningCrowdClip = recordStoreSigningCrowdClip ??
            LoadBundledAudioClip(
                "Audio/Freestyle/Reactions/success_crowd_hit");
        EnsureRecordStoreSigningAudioLoaded();
        recordStoreSigningCashClip = recordStoreSigningCashClip ??
            LoadBundledAudioClip(
                "Audio/Viral/Splice/ESM_SPG_fx_action_transaction_cash_register_ding_coins_02");
        recordStoreSigningSlideClip = recordStoreSigningSlideClip ??
            LoadBundledAudioClip(
                "Audio/Viral/Splice/ESM_FG2_FX_combat_one_shot_hit_whoosh_punch_02");
        recordStoreSigningBumpClip = recordStoreSigningBumpClip ??
            LoadBundledAudioClip("Audio/Diss/Impacts/FXT_fx_sub_impact_dry");
        recordStoreSigningResultSold = 0;
        recordStoreSigningResultRevenue = 0;
        recordStoreSigningResultFans = 0;
        recordStoreSigningResultAverage = 0;
        for (var index = 0; index < recordStoreSigningRoundScores.Length;
             index++)
        {
            recordStoreSigningRoundScores[index] = 0;
            recordStoreSigningStyleScores[index] = 0;
            recordStoreSigningRequestScores[index] = 0;
            recordStoreSigningSpeedScores[index] = 0;
        }
        GenerateRecordStoreSigningEvent();
        ClearRecordStoreCustomers();
        ClearRecordStoreSignatureAttempt();
        // Every paid event starts with a fresh autograph design. Do not carry
        // the previous event's template into the new three-round challenge.
        recordStoreAlbumLedger.playerSignatureTemplate = null;
        SaveCareerProgress();
        recordStorePage = RecordStorePageSignatureCreate;
    }

    private bool RecordStorePlayerSignatureIsValid()
    {
        return RecordStoreSignaturePointCount(
            recordStoreAlbumLedger?.playerSignatureTemplate?.strokes) >= 6;
    }

    private void DrawRecordStoreSignatureCreation()
    {
        DrawRecordStoreSigningBackdrop();
        var cover = new Rect(138f, 176f, 500f, 500f);
        DrawRecordStoreSigningAlbumCover(cover,
            RecordStoreSigningAlbumForRound(0));
        HideRecordStoreSigningDrawingLayer();
        HandleRecordStoreSigningImGuiInput(cover, true);
        DrawRecordStoreLiveSignatureStrokes(cover,
            recordStoreSignatureAttempt, Color.white, 4f);

        var title = RecordStoreSigningTitleStyle(34, Color.white,
            TextAnchor.MiddleLeft);
        GUI.Label(new Rect(698f, 142f, 380f, 80f),
            SettingsText("设计本场签名", "NEW EVENT SIGNATURE"),
            title);
        var body = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 20,
            wordWrap = true
        };
        body.normal.textColor = beatLavender;
        GUI.Label(new Rect(700f, 214f, 345f, 110f), SettingsText(
            $"写下你的艺人 ID：{playerId}\n以后粉丝会认这个。",
            $"WRITE YOUR ARTIST ID: {playerId}\nTHE FANS WILL RECOGNIZE THIS."), body);

        var hint = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            wordWrap = true
        };
        hint.normal.textColor = acid;
        GUI.Label(new Rect(700f, 345f, 340f, 70f), SettingsText(
            "按住鼠标拖动书写。支持多笔画。",
            "HOLD AND DRAG TO WRITE.\nMULTIPLE STROKES ARE SUPPORTED."), hint);

        var clear = new Rect(698f, 536f, 162f, 54f);
        if (UiButton(clear, SettingsText("清除", "CLEAR"), buttonStyle))
            ClearRecordStoreSignatureAttempt();
        var confirm = new Rect(876f, 536f, 180f, 54f);
        var enabled = GUI.enabled;
        GUI.enabled = enabled &&
                      RecordStoreSignaturePointCount(
                          recordStoreSignatureAttempt) >= 6;
        if (UiButton(confirm, SettingsText("确认签名", "CONFIRM"),
                buttonStyle))
            ConfirmRecordStorePlayerSignature();
        GUI.enabled = enabled;

        GUI.Label(new Rect(698f, 612f, 358f, 45f), SettingsText(
            "本场三轮签名都将使用这个设计。下次活动需要重新设计。",
            "USED FOR THIS EVENT ONLY. NEXT EVENT NEEDS A NEW DESIGN."), hint);
    }

    private void ConfirmRecordStorePlayerSignature()
    {
        var template = NormalizeRecordStoreSignature(
            recordStoreSignatureAttempt);
        if (RecordStoreSignaturePointCount(template?.strokes) < 6) return;
        recordStoreAlbumLedger.playerSignatureTemplate = template;
        SaveCareerProgress();
        PlayReleaseSfx(releaseRevealClip, .94f, .48f);
        BeginRecordStoreSigningRound(0);
    }

    private void GenerateRecordStoreSigningEvent()
    {
        if (RecordStoreSigningFixedGameplayTest)
        {
            recordStoreSigningRounds[0] = CreateRecordStoreSigningRound(
                SignatureRequestType.Normal);
            recordStoreSigningRounds[1] = CreateRecordStoreSigningRound(
                SignatureRequestType.Normal);
            recordStoreSigningRounds[2] = CreateRecordStoreSigningRound(
                SignatureRequestType.Normal);
            AddRecordStoreSigningDisruption(recordStoreSigningRounds[0],
                SigningDisruptionType.AlbumPull);
            AddRecordStoreSigningDisruption(recordStoreSigningRounds[1],
                SigningDisruptionType.CameraFlash);
            AddRecordStoreSigningDisruption(recordStoreSigningRounds[2],
                SigningDisruptionType.CrowdShake);
            ConfigureRecordStoreSigningAtmosphere(
                recordStoreSigningRounds[0], 0);
            ConfigureRecordStoreSigningAtmosphere(
                recordStoreSigningRounds[1], 1);
            ConfigureRecordStoreSigningAtmosphere(
                recordStoreSigningRounds[2], 2);
            recordStoreSigningRounds[2].crowdTextCount = 6;
            return;
        }

        var easy = new[]
        {
            SignatureRequestType.Normal, SignatureRequestType.Big,
            SignatureRequestType.Small
        };
        // The first event always teaches the interaction without a gimmick.
        // Later events still use the full easy pool so repeat visits vary.
        var easyRequest = recordStoreAlbumLedger == null ||
                          recordStoreAlbumLedger.signingEventCount == 0
            ? SignatureRequestType.Normal
            : easy[UnityEngine.Random.Range(0, easy.Length)];
        recordStoreSigningRounds[0] = CreateRecordStoreSigningRound(
            easyRequest);

        var medium = new[]
        {
            SignatureRequestType.Big, SignatureRequestType.Small,
            SignatureRequestType.BottomRight, SignatureRequestType.TopLeft,
            SignatureRequestType.RotateLeft, SignatureRequestType.RotateRight,
            SignatureRequestType.Vertical
        };
        recordStoreSigningRounds[1] = CreateRecordStoreSigningRound(
            medium[UnityEngine.Random.Range(0, medium.Length)]);

        var hard = new[]
        {
            SignatureRequestType.AvoidFace, SignatureRequestType.OneStroke,
            SignatureRequestType.MemorySign, SignatureRequestType.UpsideDown,
            SignatureRequestType.RotateLeft, SignatureRequestType.RotateRight,
            SignatureRequestType.Vertical
        };
        var hardRequest = hard[UnityEngine.Random.Range(0, hard.Length)];
        if (hardRequest == recordStoreSigningRounds[1].request)
            hardRequest = hard[(Array.IndexOf(hard, hardRequest) + 1) %
                               hard.Length];
        recordStoreSigningRounds[2] = CreateRecordStoreSigningRound(
            hardRequest);

        var disruptions = new[]
        {
            SigningDisruptionType.CrowdPush,
            SigningDisruptionType.TableBump,
            SigningDisruptionType.AlbumDrift,
            SigningDisruptionType.AlbumPull,
            SigningDisruptionType.CameraFlash,
            SigningDisruptionType.CrowdShake,
            SigningDisruptionType.TimePressure
        };
        if (UnityEngine.Random.value < .5f)
            AddRecordStoreSigningDisruption(recordStoreSigningRounds[1],
                disruptions[UnityEngine.Random.Range(0, disruptions.Length)]);
        var firstHardDisruption =
            disruptions[UnityEngine.Random.Range(0, disruptions.Length)];
        AddRecordStoreSigningDisruption(recordStoreSigningRounds[2],
            firstHardDisruption);
        if (UnityEngine.Random.value < .4f)
        {
            var secondIndex = UnityEngine.Random.Range(0,
                disruptions.Length - 1);
            if (disruptions[secondIndex] == firstHardDisruption)
                secondIndex = disruptions.Length - 1;
            AddRecordStoreSigningDisruption(recordStoreSigningRounds[2],
                disruptions[secondIndex]);
        }

        ConfigureRecordStoreSigningAtmosphere(recordStoreSigningRounds[0],
            0);
        ConfigureRecordStoreSigningAtmosphere(recordStoreSigningRounds[1],
            1);
        ConfigureRecordStoreSigningAtmosphere(recordStoreSigningRounds[2],
            2);
    }

    private static void ConfigureRecordStoreSigningAtmosphere(
        SigningRoundConfig config, int round)
    {
        if (config == null) return;
        config.crowdTextCount = round <= 0
            ? UnityEngine.Random.Range(2, 4)
            : round == 1
                ? UnityEngine.Random.Range(4, 6)
                : UnityEngine.Random.Range(6, 8);
        config.crowdTextSeed = UnityEngine.Random.Range(1, 1000000);
    }

    private static SigningRoundConfig CreateRecordStoreSigningRound(
        SignatureRequestType request)
    {
        var config = new SigningRoundConfig { request = request };
        switch (request)
        {
            case SignatureRequestType.Big:
                config.targetScale = 1.35f;
                break;
            case SignatureRequestType.Small:
                config.targetScale = .45f;
                break;
            case SignatureRequestType.BottomRight:
                config.targetPosition = new Vector2(.20f, .20f);
                break;
            case SignatureRequestType.TopLeft:
                config.targetPosition = new Vector2(-.20f, -.20f);
                break;
            case SignatureRequestType.RotateLeft:
                config.targetRotation = -25f;
                break;
            case SignatureRequestType.RotateRight:
                config.targetRotation = 25f;
                break;
            case SignatureRequestType.Vertical:
                config.targetRotation = 90f;
                break;
            case SignatureRequestType.UpsideDown:
                config.targetRotation = 180f;
                break;
            case SignatureRequestType.AvoidFace:
                ApplyRecordStoreSigningAvoidFaceTarget(config);
                break;
            case SignatureRequestType.OneStroke:
                config.oneStrokeOnly = true;
                config.allowClear = false;
                break;
            case SignatureRequestType.MemorySign:
                config.showReference = false;
                break;
        }
        return config;
    }

    private static void ApplyRecordStoreSigningAvoidFaceTarget(
        SigningRoundConfig config)
    {
        if (config == null ||
            config.request != SignatureRequestType.AvoidFace) return;
        // The forbidden face zone ends at normalized y=.52. A .65 template
        // scale has a maximum height of .403, so centering it at y=.75 keeps
        // the complete guide below the zone with a visible margin.
        config.targetScale = .65f;
        config.targetRotation = 0f;
        config.targetPosition = new Vector2(0f, .25f);
    }

    private static void AddRecordStoreSigningDisruption(
        SigningRoundConfig config, SigningDisruptionType disruption)
    {
        if (config == null || disruption == SigningDisruptionType.None ||
            config.disruptions.Contains(disruption)) return;
        config.disruptions.Add(disruption);
        if (disruption == SigningDisruptionType.TimePressure)
        {
            config.timeLimit = UnityEngine.Random.Range(4.5f, 6f);
            config.allowClear = false;
        }
    }

    private SigningRoundConfig CurrentRecordStoreSigningRound()
    {
        var index = Mathf.Clamp(recordStoreSigningRoundIndex, 0,
            RecordStoreSigningRoundCount - 1);
        if (recordStoreSigningRounds[index] != null)
            return recordStoreSigningRounds[index];

        // Unity hot reload can preserve the visible request enum while clearing
        // the managed round config. Rebuild from that request instead of
        // silently turning the active playtest back into a normal round.
        var fallback = CreateRecordStoreSigningRound(
            recordStoreSigningChallenge);
        ConfigureRecordStoreSigningAtmosphere(fallback, index);
        recordStoreSigningRounds[index] = fallback;
        return fallback;
    }

    private void BeginRecordStoreSigningRound(int round)
    {
        recordStoreSigningRoundIndex = Mathf.Clamp(round, 0,
            RecordStoreSigningRoundCount - 1);
        if (recordStoreSigningRounds[recordStoreSigningRoundIndex] == null)
            GenerateRecordStoreSigningEvent();
        var config = CurrentRecordStoreSigningRound();
        recordStoreSigningChallenge = config.request;
        recordStoreSigningTargetScale = config.targetScale;
        recordStoreSigningTargetRotation = config.targetRotation;
        recordStoreSigningTargetPosition = config.targetPosition;
        recordStoreSigningRoundScoreShown = false;
        // A timed round gets a separate warning phase. Its actual gameplay
        // clock starts only after the warning has finished.
        recordStoreSigningRoundStartedAt = Time.unscaledTime +
            (config.timeLimit > 0f
                ? RecordStoreSigningTimedReadyDuration
                : 0f);
        recordStoreSigningFirstStrokeAt = 0f;
        recordStoreSigningRoundSubmittedAt = 0f;
        recordStoreSigningLastBumpSfxCycle = -1;
        recordStoreSigningLastFlashCycle = -1;
        recordStoreSigningFlashSfxPlayed = false;
        recordStoreSigningReferenceHiddenUntil = 0f;
        recordStoreSigningSlideOutSfxPlayed = false;
        recordStoreSigningCheerPlayed = false;
        recordStoreSigningGirlScreamPlayed = false;
        recordStoreSigningAmbientVoiceAt = UnityEngine.Random.Range(1.4f,
            3.2f);
        recordStoreSigningCheerAt = recordStoreSigningRoundIndex == 1
            ? UnityEngine.Random.Range(.55f, .95f)
            : UnityEngine.Random.Range(.65f, 1.8f);
        recordStoreSigningGirlScreamAt = recordStoreSigningRoundIndex == 2
            ? .65f
            : UnityEngine.Random.Range(.8f, 2.2f);
        ClearRecordStoreSignatureAttempt();
        recordStorePage = RecordStorePageSigningEvent;
        StartRecordStoreSigningCrowdLoop(recordStoreSigningRoundIndex);
        PlayReleaseSfx(recordStoreSigningSlideClip ?? releaseTickClip,
            1.08f + recordStoreSigningRoundIndex * .04f, .20f);
    }

    private void EnsureRecordStoreSigningAudioLoaded()
    {
        if (recordStoreSigningCrowdLoopClip == null)
            recordStoreSigningCrowdLoopClip = LoadBundledAudioClip(
                "Audio/RecordStoreSigning/" +
                "BRS_Crowd_Teens_Lrg_Talk_Loudly_Party-Club_2");
        if (recordStoreSigningShutterClip == null)
            recordStoreSigningShutterClip = LoadBundledAudioClip(
                "Audio/RecordStoreSigning/" +
                "BRS_Camera_Canon_T2i_Shutter_30_Very_Close_3");
        if (recordStoreSigningMultiShutterClip == null)
            recordStoreSigningMultiShutterClip = LoadBundledAudioClip(
                "Audio/RecordStoreSigning/" +
                "BRS_Camera_Canon_T2i_Shutter_2500_Close_Multi_1");
        if (recordStoreSigningBoysCheerClip == null)
            recordStoreSigningBoysCheerClip = LoadBundledAudioClip(
                "Audio/RecordStoreSigning/" +
                "BRS_Crowd_Teen_Grad_Scream_Boys");
        if (recordStoreSigningGirlsScreamClip == null)
            recordStoreSigningGirlsScreamClip = LoadBundledAudioClip(
                "Audio/RecordStoreSigning/" +
                "BRS_Crowd_Teen_Grad_Scream_Girls_2");
        if (recordStoreSigningGirlsScreamClip != null &&
            recordStoreSigningGirlsScreamClip.loadState ==
            AudioDataLoadState.Unloaded)
            recordStoreSigningGirlsScreamClip.LoadAudioData();
        if (recordStoreSigningMuffledLaughClip == null)
            recordStoreSigningMuffledLaughClip = LoadBundledAudioClip(
                "Audio/AlteredExclusiveSfx/laugh_behind_you");
        if (recordStoreSigningPenClip == null)
            recordStoreSigningPenClip = LoadBundledAudioClip(
                "Audio/RecordStoreSigning/pen_writing_stable_loop");
    }

    private AudioSource EnsureRecordStoreSigningCrowdLoopSource()
    {
        if (recordStoreSigningCrowdLoopSource != null)
            return recordStoreSigningCrowdLoopSource;
        const string sourceName = "Record Store Signing Crowd Loop";
        var sourceTransform = transform.Find(sourceName);
        if (sourceTransform == null)
        {
            var sourceObject = new GameObject(sourceName);
            sourceTransform = sourceObject.transform;
            sourceTransform.SetParent(transform, false);
        }
        recordStoreSigningCrowdLoopSource =
            sourceTransform.GetComponent<AudioSource>();
        if (recordStoreSigningCrowdLoopSource == null)
            recordStoreSigningCrowdLoopSource =
                sourceTransform.gameObject.AddComponent<AudioSource>();
        recordStoreSigningCrowdLoopSource.playOnAwake = false;
        recordStoreSigningCrowdLoopSource.loop = true;
        recordStoreSigningCrowdLoopSource.spatialBlend = 0f;
        recordStoreSigningCrowdLoopSource.ignoreListenerPause = true;
        recordStoreSigningCrowdLoopSource.priority = 8;
        return recordStoreSigningCrowdLoopSource;
    }

    private void StartRecordStoreSigningCrowdLoop(int round)
    {
        EnsureRecordStoreSigningAudioLoaded();
        if (recordStoreSigningCrowdLoopClip == null) return;
        var source = EnsureRecordStoreSigningCrowdLoopSource();
        source.volume = round <= 0 ? .16f : round == 1 ? .192f : .28f;
        if (source.clip == recordStoreSigningCrowdLoopClip &&
            source.isPlaying) return;
        source.Stop();
        source.clip = recordStoreSigningCrowdLoopClip;
        source.time = 0f;
        source.Play();
    }

    private void StopRecordStoreSigningCrowdLoop()
    {
        if (recordStoreSigningCrowdLoopSource == null) return;
        recordStoreSigningCrowdLoopSource.Stop();
        recordStoreSigningCrowdLoopSource.time = 0f;
    }

    private AudioSource EnsureRecordStoreSigningPenLoopSource()
    {
        if (recordStoreSigningPenLoopSource != null)
            return recordStoreSigningPenLoopSource;
        const string sourceName = "Record Store Signing Pen Loop";
        var sourceTransform = transform.Find(sourceName);
        if (sourceTransform == null)
        {
            var sourceObject = new GameObject(sourceName);
            sourceTransform = sourceObject.transform;
            sourceTransform.SetParent(transform, false);
        }
        recordStoreSigningPenLoopSource =
            sourceTransform.GetComponent<AudioSource>();
        if (recordStoreSigningPenLoopSource == null)
            recordStoreSigningPenLoopSource =
                sourceTransform.gameObject.AddComponent<AudioSource>();
        recordStoreSigningPenLoopSource.playOnAwake = false;
        recordStoreSigningPenLoopSource.loop = true;
        recordStoreSigningPenLoopSource.spatialBlend = 0f;
        recordStoreSigningPenLoopSource.ignoreListenerPause = true;
        recordStoreSigningPenLoopSource.priority = 8;
        recordStoreSigningPenLoopSource.volume = .28f;
        recordStoreSigningPenLoopSource.pitch = 1f;
        return recordStoreSigningPenLoopSource;
    }

    private void StartRecordStoreSigningPenLoop()
    {
        EnsureRecordStoreSigningAudioLoaded();
        if (recordStoreSigningPenClip == null) return;
        var source = EnsureRecordStoreSigningPenLoopSource();
        if (source.clip == recordStoreSigningPenClip && source.isPlaying)
            return;
        source.Stop();
        source.clip = recordStoreSigningPenClip;
        source.time = 0f;
        source.Play();
    }

    private void StopRecordStoreSigningPenLoop()
    {
        if (recordStoreSigningPenLoopSource == null) return;
        recordStoreSigningPenLoopSource.Stop();
        recordStoreSigningPenLoopSource.time = 0f;
    }

    private void UpdateRecordStoreSigningPenLoop()
    {
        if (recordStoreSigningPenLoopSource == null ||
            !recordStoreSigningPenLoopSource.isPlaying) return;
        if (recordStoreSigningImGuiDrawing && Input.GetMouseButton(0) &&
            (recordStorePage == RecordStorePageSignatureCreate ||
             recordStorePage == RecordStorePageSigningEvent)) return;
        StopRecordStoreSigningPenLoop();
    }

    private void DrawRecordStoreSigningEvent()
    {
        DrawRecordStoreSigningBackdrop();
        var config = CurrentRecordStoreSigningRound();
        // Hot reload can preserve a round generated before request defaults
        // changed. Reassert the safe target so the current playtest updates too.
        ApplyRecordStoreSigningAvoidFaceTarget(config);
        var timedRoundPreparing =
            RecordStoreSigningTimePressurePreparing(config);
        var elapsed = Mathf.Max(0f,
            Time.unscaledTime - recordStoreSigningRoundStartedAt);
        var memoryPreviewing =
            RecordStoreSigningMemoryPreviewing(config, elapsed);
        DrawRecordStoreSigningCrowdText(config, elapsed);
        var requestLabel = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        requestLabel.normal.textColor = beatLavender;
        GUI.Label(new Rect(440f, 65f, 300f, 22f),
            SettingsText("当前要求", "CURRENT REQUEST"), requestLabel);
        var challenge = RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.TimePressure)
            ? SettingsText("快点！", "HURRY UP!")
            : RecordStoreSigningChallengeText();
        var title = RecordStoreSigningTitleStyle(36, Color.white,
            TextAnchor.MiddleCenter);
        GUI.Label(new Rect(280f, 84f, 620f, 55f), challenge, title);

        var roundStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 13,
            fontStyle = FontStyle.Bold
        };
        roundStyle.normal.textColor = beatLavender;
        GUI.Label(new Rect(430f, 137f, 320f, 28f),
            SettingsText(
                $"第 {recordStoreSigningRoundIndex + 1} / " +
                $"{RecordStoreSigningRoundCount} 个签名",
                $"SIGNATURE {recordStoreSigningRoundIndex + 1} / " +
                RecordStoreSigningRoundCount), roundStyle);

        // The cover, guide, existing ink and hit area all use the same moving
        // rect, so disruptions move the physical album without separating the
        // pointer from the signature surface.
        var cover = new Rect(330f, 174f, RecordStoreSigningPlayAreaSize,
            RecordStoreSigningPlayAreaSize);
        cover.position += RecordStoreSigningAlbumOffset(config, elapsed);
        DrawRecordStoreSigningAlbumCover(cover,
            RecordStoreSigningAlbumForRound(recordStoreSigningRoundIndex));
        HideRecordStoreSigningDrawingLayer();
        if (config.request == SignatureRequestType.AvoidFace)
            DrawRecordStoreSigningForbiddenArea(cover);
        if (RecordStoreSigningReferenceVisible(config, elapsed) &&
            RecordStorePlayerSignatureIsValid())
        {
            var reference = TransformRecordStoreSignature(
                recordStoreAlbumLedger.playerSignatureTemplate.strokes,
                config.targetScale, config.targetRotation,
                config.targetPosition);
            DrawRecordStoreNormalizedSignatureStrokes(cover, reference,
                new Color(.12f, .62f, 1f, .92f), 8f);
        }
        HandleRecordStoreSigningImGuiInput(cover,
            !recordStoreSigningRoundScoreShown && !timedRoundPreparing &&
            !memoryPreviewing);
        DrawRecordStoreLiveSignatureStrokes(cover,
            recordStoreSignatureAttempt, Color.white, 4f);
        DrawRecordStoreSigningHands(
            RecordStoreSigningAlbumOffset(config, elapsed));

        var side = new Rect(892f, 396f, 250f, 296f);
        GUI.color = new Color(.015f, .008f, .03f, .92f);
        GUI.DrawTexture(side, whiteTexture);
        GUI.color = new Color(.40f, .26f, .50f);
        DrawOutline(side, 2f);
        GUI.color = Color.white;
        var hint = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 16,
            wordWrap = true
        };
        hint.normal.textColor = beatLavender;
        GUI.Label(new Rect(side.x + 18f, side.y + 18f,
            side.width - 36f, 92f),
            RecordStoreSigningRoundInstruction(config), hint);

        DrawRecordStoreSigningDisruptionStatus(new Rect(side.x + 18f,
            side.y + 116f, side.width - 36f, 52f), config, elapsed);

        var clear = new Rect(side.x + 18f, side.yMax - 104f,
            side.width - 36f, 40f);
        var enabled = GUI.enabled;
        GUI.enabled = enabled && !recordStoreSigningRoundScoreShown &&
                      !timedRoundPreparing && !memoryPreviewing &&
                      (config.allowClear ||
                       recordStoreSigningFirstStrokeAt <= 0f);
        if (UiButton(clear, SettingsText("清除", "CLEAR"), buttonStyle))
            ClearRecordStoreSignatureAttempt();
        GUI.enabled = enabled;
        var done = new Rect(side.x + 18f, side.yMax - 52f,
            side.width - 36f, 40f);
        GUI.enabled = enabled && !recordStoreSigningRoundScoreShown &&
                      !timedRoundPreparing && !memoryPreviewing &&
                      RecordStoreSignaturePointCount(
                          recordStoreSignatureAttempt) >= 2;
        if (UiButton(done, SettingsText("完成签名", "DONE"), buttonStyle))
            SubmitRecordStoreSigningRound();
        GUI.enabled = enabled;

        if (recordStoreSigningRoundScoreShown)
        {
            DrawRecordStoreSigningRoundFeedback();
            if (recordStoreSigningRoundIndex ==
                RecordStoreSigningRoundCount - 1)
                DrawRecordStoreSigningFinalClimax();
        }
        if (Time.unscaledTime < recordStoreSigningFlashUntil)
        {
            var alpha = Mathf.Clamp01((recordStoreSigningFlashUntil -
                                       Time.unscaledTime) / .14f);
            GUI.color = new Color(1f, 1f, 1f, alpha * .72f);
            GUI.DrawTexture(new Rect(0f, 60f, 1180f, 700f), whiteTexture);
            GUI.color = Color.white;
        }
        if (timedRoundPreparing)
            DrawRecordStoreSigningTimePressureReady(config);
        UpdateRecordStoreSigningAudio(elapsed);
        UpdateRecordStoreSigningTimedEvents(config, elapsed);
    }

    private void SubmitRecordStoreSigningRound()
    {
        if (recordStoreSigningRoundScoreShown ||
            !RecordStorePlayerSignatureIsValid()) return;
        StopRecordStoreSigningPenLoop();
        var config = CurrentRecordStoreSigningRound();
        var normalizedAttempt =
            ConvertRecordStoreLocalSignatureToNormalized(
                recordStoreSignatureAttempt,
                RecordStoreSigningPlayAreaSize,
                RecordStoreSigningPlayAreaSize);
        var styleScore = ScoreRecordStoreSignatureStyle(
            recordStoreAlbumLedger.playerSignatureTemplate,
            normalizedAttempt);
        var requestScore = ScoreRecordStoreSignatureRequest(
            recordStoreAlbumLedger.playerSignatureTemplate,
            normalizedAttempt, config);
        var duration = (recordStoreSigningFirstStrokeAt > 0f
            ? Time.unscaledTime - recordStoreSigningFirstStrokeAt
            : Time.unscaledTime - recordStoreSigningRoundStartedAt);
        var speedScore = ScoreRecordStoreSignatureSpeed(duration);
        var score = Mathf.RoundToInt(styleScore * .5f +
                                     requestScore * .35f +
                                     speedScore * .15f);
        recordStoreSigningStyleScores[recordStoreSigningRoundIndex] =
            styleScore;
        recordStoreSigningRequestScores[recordStoreSigningRoundIndex] =
            requestScore;
        recordStoreSigningSpeedScores[recordStoreSigningRoundIndex] =
            speedScore;
        recordStoreSigningRoundScores[recordStoreSigningRoundIndex] = score;
        recordStoreSigningRoundScoreShown = true;
        recordStoreSigningRoundSubmittedAt = Time.unscaledTime;
        PlayRecordStoreSigningSubmitAudio();
    }

    private void UpdateRecordStoreSigningAudio(float elapsed)
    {
        if (recordStoreSigningRoundScoreShown) return;
        StartRecordStoreSigningCrowdLoop(recordStoreSigningRoundIndex);

        if (recordStoreSigningRoundIndex == 0)
        {
            if (elapsed < recordStoreSigningAmbientVoiceAt) return;
            var useLaugh = UnityEngine.Random.value < .55f;
            PlayReleaseSfx(useLaugh
                    ? recordStoreSigningMuffledLaughClip
                    : recordStoreSigningCrowdClip,
                useLaugh ? .82f : .94f, useLaugh ? .09f : .10f);
            recordStoreSigningAmbientVoiceAt = elapsed +
                UnityEngine.Random.Range(3.8f, 6.4f);
            return;
        }

        if (!recordStoreSigningCheerPlayed &&
            elapsed >= recordStoreSigningCheerAt)
        {
            recordStoreSigningCheerPlayed = true;
            PlayReleaseSfx(recordStoreSigningBoysCheerClip,
                UnityEngine.Random.Range(.94f, 1.04f),
                recordStoreSigningRoundIndex == 1 ? .25f : .31f);
        }

        if (recordStoreSigningRoundIndex < 2 ||
            elapsed < recordStoreSigningGirlScreamAt) return;
        recordStoreSigningGirlScreamPlayed = true;
        PlayReleaseSfx(recordStoreSigningGirlsScreamClip,
            UnityEngine.Random.Range(.97f, 1.04f), .82f);
        recordStoreSigningGirlScreamAt = elapsed +
            UnityEngine.Random.Range(6f, 8f);
    }

    private void PlayRecordStoreSigningSubmitAudio()
    {
        EnsureRecordStoreSigningAudioLoaded();
        if (recordStoreSigningRoundIndex == 0)
        {
            PlayReleaseSfx(recordStoreSigningShutterClip ?? releaseRevealClip,
                1f, .64f);
            return;
        }

        if (recordStoreSigningRoundIndex == 1)
        {
            if (!recordStoreSigningFlashSfxPlayed)
            {
                recordStoreSigningFlashSfxPlayed = true;
                recordStoreSigningFlashUntil = Time.unscaledTime + .12f;
                recordStoreSigningReferenceHiddenUntil =
                    Time.unscaledTime +
                    RecordStoreSigningReferenceHiddenDuration;
                PlayReleaseSfx(
                    recordStoreSigningShutterClip ?? releaseRevealClip,
                    1f, .62f);
            }
            if (!recordStoreSigningCheerPlayed)
            {
                recordStoreSigningCheerPlayed = true;
                PlayReleaseSfx(recordStoreSigningBoysCheerClip ??
                    recordStoreSigningCrowdClip, 1f, .27f);
            }
            return;
        }

        PlayReleaseSfx(recordStoreSigningMultiShutterClip ??
            recordStoreSigningShutterClip ?? releaseRevealClip, 1f, .68f);
        recordStoreSigningFlashUntil = Time.unscaledTime + .22f;
        if (!recordStoreSigningCheerPlayed)
        {
            recordStoreSigningCheerPlayed = true;
            PlayReleaseSfx(recordStoreSigningBoysCheerClip ??
                recordStoreSigningCrowdClip, 1f, .30f);
        }
        if (recordStoreSigningGirlScreamPlayed) return;
        recordStoreSigningGirlScreamPlayed = true;
        PlayReleaseSfx(recordStoreSigningGirlsScreamClip, 1f, .72f);
    }

    private void DrawRecordStoreSigningRoundFeedback()
    {
        var card = new Rect(376f, 270f, 428f, 310f);
        GUI.color = new Color(.008f, .004f, .018f, .97f);
        GUI.DrawTexture(card, whiteTexture);
        GUI.color = beatRose;
        DrawOutline(card, 3f);
        GUI.color = Color.white;
        var score = recordStoreSigningRoundScores[
            recordStoreSigningRoundIndex];
        var scoreStyle = RecordStoreSigningTitleStyle(42,
            score >= 75 ? acid : new Color(1f, .35f, .42f),
            TextAnchor.MiddleCenter);
        GUI.Label(new Rect(card.x + 30f, card.y + 25f,
            card.width - 60f, 55f), score + "%", scoreStyle);
        var gradeStyle = RecordStoreSigningTitleStyle(20, Color.white,
            TextAnchor.MiddleCenter);
        GUI.Label(new Rect(card.x + 25f, card.y + 76f,
            card.width - 50f, 34f),
            RecordStoreSigningScoreGrade(score), gradeStyle);
        DrawRecordStoreSigningScoreLine(card, 120f,
            SettingsText("字迹", "STYLE"),
            recordStoreSigningStyleScores[recordStoreSigningRoundIndex]);
        DrawRecordStoreSigningScoreLine(card, 160f,
            SettingsText("要求", "REQUEST"),
            recordStoreSigningRequestScores[recordStoreSigningRoundIndex]);
        DrawRecordStoreSigningScoreLine(card, 200f,
            SettingsText("速度", "SPEED"),
            recordStoreSigningSpeedScores[recordStoreSigningRoundIndex]);

        var thanks = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };
        thanks.normal.textColor = beatLavender;
        GUI.Label(new Rect(card.x + 30f, card.yMax - 52f,
            card.width - 60f, 28f),
            Time.unscaledTime - recordStoreSigningRoundSubmittedAt > .82f
                ? SettingsText("谢谢！！", "THANKS!!") : "...", thanks);
    }

    private void DrawRecordStoreSigningScoreLine(Rect card, float y,
        string label, int score)
    {
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(card.x + 72f, card.y + y, 190f, 28f),
            label, style);
        style.alignment = TextAnchor.MiddleRight;
        style.normal.textColor = score >= 75 ? acid : beatLavender;
        GUI.Label(new Rect(card.x + 250f, card.y + y, 104f, 28f),
            score.ToString(), style);
    }

    private void DrawRecordStoreSigningFinalClimax()
    {
        var elapsed = Time.unscaledTime -
                      recordStoreSigningRoundSubmittedAt;
        if (elapsed < .16f || elapsed > 1.28f) return;
        var messages = new[]
        {
            SettingsText("谢谢！", "THANKS!"),
            SettingsText("下一个到我！", "ME NEXT!"),
            SettingsText("签这个！", "SIGN THIS!"),
            SettingsText("看这边！", "OVER HERE!"),
            SettingsText("嘿！", "YO!!"),
            SettingsText("这个也要签！", "THIS ONE TOO!")
        };
        var style = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        for (var index = 0; index < messages.Length; index++)
        {
            var local = Mathf.Clamp01((elapsed - .16f - index * .055f) /
                                      .24f);
            var alpha = Mathf.Sin(local * Mathf.PI) * .92f;
            if (alpha <= .01f) continue;
            var left = index % 2 == 0;
            var x = left ? 12f : 928f;
            var y = 174f + index % 3 * 102f +
                    Mathf.Sin(elapsed * 24f + index) * 4f;
            style.fontSize = 22 + index % 3 * 3;
            style.normal.textColor = new Color(1f, .30f, .52f, alpha);
            GUI.Label(new Rect(x, y, 260f, 52f), messages[index], style);
        }
    }

    private void CompleteRecordStoreSigningEvent()
    {
        StopRecordStoreSigningPenLoop();
        HideRecordStoreSigningDrawingLayer();
        StopRecordStoreSigningCrowdLoop();
        var scoreTotal = 0;
        for (var index = 0; index < recordStoreSigningRoundScores.Length;
             index++)
            scoreTotal += recordStoreSigningRoundScores[index];
        recordStoreSigningResultAverage = Mathf.RoundToInt(
            scoreTotal / (float)RecordStoreSigningRoundCount);
        recordStoreSigningResultFans = RecordStoreSigningFanBonus(
            recordStoreSigningResultAverage);

        var sold = 0;
        var revenue = 0;
        if (recordStoreAlbumLedger?.albums != null)
            for (var index = 0;
                 index < recordStoreAlbumLedger.albums.Count; index++)
            {
                var album = recordStoreAlbumLedger.albums[index];
                var stock = RecordStoreAlbumStock(album);
                if (album == null || stock <= 0) continue;
                var income = stock * RecordStoreAlbumUnitPrice(album);
                album.sold += stock;
                album.cumulativeIncome += income;
                album.customerSalesVisualized = album.sold;
                album.salesRemainder = 0f;
                sold += stock;
                revenue += income;
            }

        recordStoreSigningResultSold = sold;
        recordStoreSigningResultRevenue = revenue;
        cash += revenue;
        fans += recordStoreSigningResultFans;
        recordStoreAlbumLedger.signingEventCount++;
        recordStoreAlbumLedger.lastSigningAverageScore =
            recordStoreSigningResultAverage;
        recordStoreAlbumLedger.totalSigningEventRecordsSold += sold;
        recordStoreSigningResultStartedAt = Time.unscaledTime;
        recordStorePage = RecordStorePageSigningResult;
        status = SettingsText(
            $"店内签售：售出 {sold} 张 · 收入 ¥{revenue} · 粉丝 +{recordStoreSigningResultFans}",
            $"IN-STORE SIGNING: {sold} SOLD · ${revenue} · +{recordStoreSigningResultFans} FANS");
        SaveCareerProgress();
        PlayReleaseSfx(recordStoreSigningCashClip, 1f, .60f);
        PlayReleaseSfx(releaseRewardClip, 1.05f, .74f);
    }

    private void DrawRecordStoreSigningResult()
    {
        HideRecordStoreSigningDrawingLayer();
        // The store floor is already rendered behind this page. Keep it visible
        // so the empty shelves are part of the SOLD OUT payoff.
        GUI.color = new Color(.004f, .002f, .012f, .58f);
        GUI.DrawTexture(new Rect(0f, 60f, 1180f, 700f), whiteTexture);
        GUI.color = Color.white;
        var card = new Rect(258f, 82f, 664f, 620f);
        DrawRecordStoreOverlayPanel(card, beatRose);
        var kicker = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };
        kicker.normal.textColor = beatLavender;
        var kickerText = SettingsText("店内签售", "IN-STORE SIGNING");
        var kickerRect = new Rect(card.x + 30f, card.y + 20f,
            card.width - 60f, 32f);
        GUI.Label(kickerRect, kickerText,
            FitSingleLineStyle(kicker, kickerText, kickerRect.width));
        var reveal = Mathf.Clamp01((Time.unscaledTime -
                                    recordStoreSigningResultStartedAt) /
                                   1.8f);
        var soldOut = RecordStoreSigningTitleStyle(54,
            new Color(1f, .12f, .16f), TextAnchor.MiddleCenter);
        var resultHeadline = reveal >= 1f
            ? SettingsText("售罄", "SOLD OUT")
            : SettingsText("正在清空货架……", "CLEARING SHELVES...");
        var headlineRect = new Rect(card.x + 35f, card.y + 48f,
            card.width - 70f, 82f);
        GUI.Label(headlineRect, resultHeadline,
            FitSingleLineStyle(soldOut, resultHeadline,
                headlineRect.width - 12f));

        var displayedSold = Mathf.RoundToInt(
            recordStoreSigningResultSold * reveal);
        var displayedRevenue = Mathf.RoundToInt(
            recordStoreSigningResultRevenue * reveal);

        DrawRecordStoreSigningResultRow(card, 145f,
            SettingsText("售出唱片", "RECORDS SOLD"),
            displayedSold.ToString());
        DrawRecordStoreSigningResultRow(card, 191f,
            SettingsText("销售收入", "SALES"),
            SettingsText("+¥" + displayedRevenue,
                "+$" + displayedRevenue));
        DrawRecordStoreSigningResultRow(card, 237f,
            SettingsText("活动费用", "EVENT COST"),
            SettingsText("-¥" + RecordStoreSigningEventCost,
                "-$" + RecordStoreSigningEventCost));
        DrawRecordStoreSigningResultRow(card, 283f,
            SettingsText("净收入", "PROFIT"),
            SettingsText(
                (recordStoreSigningResultRevenue -
                 RecordStoreSigningEventCost >= 0 ? "+¥" : "-¥") +
                Mathf.Abs(recordStoreSigningResultRevenue -
                          RecordStoreSigningEventCost),
                (recordStoreSigningResultRevenue -
                 RecordStoreSigningEventCost >= 0 ? "+$" : "-$") +
                Mathf.Abs(recordStoreSigningResultRevenue -
                          RecordStoreSigningEventCost)));
        DrawRecordStoreSigningResultRow(card, 345f,
            SettingsText("粉丝奖励", "FANS"),
            "+" + recordStoreSigningResultFans);

        DrawRecordStoreSigningSalesPops(card, reveal);

        var note = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 16,
            wordWrap = true
        };
        note.normal.textColor = acid;
        GUI.Label(new Rect(card.x + 60f, card.y + 435f,
            card.width - 120f, 52f), SettingsText(
            "货架已经清空。下次签售前记得多补点货。",
            "THE SHELVES ARE EMPTY.\nRESTOCK BEFORE THE NEXT SIGNING."), note);
        var close = new Rect(card.center.x - 155f, card.yMax - 72f,
            310f, 48f);
        var enabled = GUI.enabled;
        GUI.enabled = enabled && reveal >= 1f;
        var clicked = UiButton(close,
            SettingsText("回到唱片店", "BACK TO STORE"), buttonStyle);
        GUI.enabled = enabled;
        if (!clicked) return;
        recordStorePage = RecordStorePageFloor;
        ClearRecordStoreSignatureAttempt();
    }

    private void DrawRecordStoreSigningResultRow(Rect card, float y,
        string label, string value)
    {
        var row = new Rect(card.x + 82f, card.y + y,
            card.width - 164f, 46f);
        GUI.color = new Color(.075f, .045f, .10f, .86f);
        GUI.DrawTexture(row, whiteTexture);
        GUI.color = Color.white;
        var labelStyle = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16
        };
        labelStyle.normal.textColor = beatLavender;
        var valueStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 22,
            fontStyle = FontStyle.Bold
        };
        valueStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(row.x + 16f, row.y, row.width - 32f,
            row.height), label, labelStyle);
        GUI.Label(new Rect(row.x + 16f, row.y, row.width - 32f,
            row.height), value, valueStyle);
    }

    private void DrawRecordStoreSigningSalesPops(Rect card, float reveal)
    {
        if (recordStoreSigningResultSold <= 0 || reveal <= .02f ||
            reveal >= .98f) return;
        var popCount = Mathf.Min(6, recordStoreSigningResultSold);
        var style = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        for (var index = 0; index < popCount; index++)
        {
            var start = .04f + index * .11f;
            var local = Mathf.Clamp01((reveal - start) / .24f);
            var alpha = Mathf.Sin(local * Mathf.PI);
            if (alpha <= .01f) continue;
            var left = index % 2 == 0;
            var x = left ? 22f : card.xMax + 16f;
            var y = 196f + index % 3 * 112f - local * 18f;
            style.normal.textColor = new Color(.70f, 1f, .38f, alpha);
            var salePrice = RecordStoreSigningResultUnitPrice();
            GUI.Label(new Rect(x, y, 220f, 36f), SettingsText(
                "+¥" + salePrice,
                "+$" + salePrice), style);
        }
    }

    private int RecordStoreSigningResultUnitPrice()
    {
        // The pop effect mirrors what the store actually pays per copy for
        // the album being signed, including cohesion-tier pricing.
        var ledger = recordStoreAlbumLedger;
        var album = string.IsNullOrEmpty(ledger?.lastSigningAlbumId)
            ? null
            : ledger.albums?.Find(item => item != null &&
                item.id == ledger.lastSigningAlbumId);
        var price = RecordStoreAlbumUnitPrice(album);
        return price > 0 ? price : RecordStoreAlbumSalePrice;
    }

    private void DrawRecordStoreSigningBackdrop()
    {
        EnsureRecordStoreSigningVisualsLoaded();
        var backdrop = new Rect(0f, 60f, 1180f, 700f);
        GUI.color = Color.white;
        if (recordStoreSigningBackdropTexture != null)
            GUI.DrawTexture(backdrop, recordStoreSigningBackdropTexture,
                ScaleMode.StretchToFill, true);
        else
        {
            GUI.color = new Color(.025f, .008f, .03f, .98f);
            GUI.DrawTexture(backdrop, whiteTexture);
        }
        GUI.color = new Color(1f, .34f, .62f, .95f);
        GUI.DrawTexture(new Rect(0f, 60f, 1180f, 3f), whiteTexture);
        GUI.color = Color.white;
    }

    private void EnsureRecordStoreSigningVisualsLoaded()
    {
        if (recordStoreSigningBackdropTexture == null)
        {
            recordStoreSigningBackdropTexture =
                Resources.Load<Texture2D>(RecordStoreSigningBackdropResource);
            if (recordStoreSigningBackdropTexture != null)
            {
                recordStoreSigningBackdropTexture.filterMode = FilterMode.Point;
                recordStoreSigningBackdropTexture.wrapMode =
                    TextureWrapMode.Clamp;
            }
        }
        if (recordStoreSigningHandsTexture != null) return;
        recordStoreSigningHandsTexture =
            Resources.Load<Texture2D>(RecordStoreSigningHandsResource);
        if (recordStoreSigningHandsTexture == null) return;
        recordStoreSigningHandsTexture.filterMode = FilterMode.Point;
        recordStoreSigningHandsTexture.wrapMode = TextureWrapMode.Clamp;
    }

    private void DrawRecordStoreSigningHands(Vector2 albumOffset)
    {
        EnsureRecordStoreSigningVisualsLoaded();
        if (recordStoreSigningHandsTexture == null) return;
        var hands = new Rect(albumOffset.x, 60f + albumOffset.y,
            1180f, 700f);
        GUI.color = Color.white;
        GUI.DrawTexture(hands, recordStoreSigningHandsTexture,
            ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
    }

    private void DrawRecordStoreSigningAlbumCover(Rect rect,
        RecordStoreAlbumData album)
    {
        GUI.color = new Color(.025f, .014f, .04f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
        if (album != null) DrawRecordStoreAlbumCover(rect, album);
        GUI.color = new Color(.02f, .008f, .035f, .16f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.78f, .58f, .50f, .92f);
        DrawOutline(rect, 2f);
        GUI.color = Color.white;
    }

    private RecordStoreAlbumData RecordStoreSigningAlbumForRound(int round)
    {
        if (recordStoreAlbumLedger?.albums == null) return null;
        var stocked = new List<RecordStoreAlbumData>();
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count;
             index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            if (album != null && RecordStoreAlbumStock(album) > 0)
                stocked.Add(album);
        }
        return stocked.Count == 0 ? LatestRecordStoreAlbum() :
            stocked[Mathf.Abs(round) % stocked.Count];
    }

    private GUIStyle RecordStoreSigningTitleStyle(int fontSize, Color color,
        TextAnchor alignment)
    {
        var style = new GUIStyle(titleStyle)
        {
            alignment = alignment,
            fontSize = fontSize,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        style.normal.textColor = color;
        return style;
    }

    private string RecordStoreSigningChallengeText()
    {
        switch (recordStoreSigningChallenge)
        {
            case SignatureRequestType.Big:
                return SettingsText("签大一点！", "MAKE IT HUGE!");
            case SignatureRequestType.Small:
                return SettingsText("签小一点！", "KEEP IT TINY!");
            case SignatureRequestType.BottomRight:
                return SettingsText("签在右下角！", "BOTTOM RIGHT!");
            case SignatureRequestType.TopLeft:
                return SettingsText("签在左上角！", "TOP LEFT!");
            case SignatureRequestType.RotateLeft:
            case SignatureRequestType.RotateRight:
                return SettingsText("斜着签！", "MAKE IT SLANTED!");
            case SignatureRequestType.Vertical:
                return SettingsText("竖着签！", "SIGN IT SIDEWAYS!");
            case SignatureRequestType.AvoidFace:
                return SettingsText("别挡住脸！", "DON'T COVER THE FACE!");
            case SignatureRequestType.OneStroke:
                return SettingsText("一笔完成！", "ONE STROKE!");
            case SignatureRequestType.MemorySign:
                return SettingsText("凭记忆签！", "NO PEEKING!");
            case SignatureRequestType.UpsideDown:
                return SettingsText("倒着签！", "UPSIDE DOWN!");
            default:
                return SettingsText("照着签！", "JUST SIGN IT!");
        }
    }

    private string RecordStoreSigningRequestInstruction()
    {
        switch (recordStoreSigningChallenge)
        {
            case SignatureRequestType.Big:
                return SettingsText("这次签大一点。", "MAKE IT BIGGER THAN YOUR ORIGINAL.");
            case SignatureRequestType.Small:
                return SettingsText("这次签小一点。", "KEEP THIS ONE SMALL.");
            case SignatureRequestType.BottomRight:
                return SettingsText("把签名留在封面右下角。", "KEEP THE SIGNATURE IN THE BOTTOM RIGHT.");
            case SignatureRequestType.TopLeft:
                return SettingsText("把签名留在封面左上角。", "KEEP THE SIGNATURE IN THE TOP LEFT.");
            case SignatureRequestType.RotateLeft:
            case SignatureRequestType.RotateRight:
                return SettingsText("照着参考线斜着签。", "FOLLOW THE GUIDE AND SIGN IT DIAGONALLY.");
            case SignatureRequestType.Vertical:
                return SettingsText("把签名竖过来。", "TURN THE SIGNATURE SIDEWAYS.");
            case SignatureRequestType.AvoidFace:
                return SettingsText("别挡住封面人物。红色区域会扣要求分。", "DON'T COVER THE FACE. THE RED ZONE LOWERS REQUEST SCORE.");
            case SignatureRequestType.OneStroke:
                return SettingsText("只能一笔完成，松开就交卷。", "ONE STROKE ONLY. RELEASING ENDS THE SIGNATURE.");
            case SignatureRequestType.MemorySign:
                return SettingsText("记住它，参考线马上会消失。", "MEMORIZE IT. THE GUIDE WILL DISAPPEAR.");
            case SignatureRequestType.UpsideDown:
                return SettingsText("把签名倒过来。", "SIGN IT UPSIDE DOWN.");
            default:
                return SettingsText("沿着浅蓝色参考线重新签名。", "TRACE THE PALE BLUE GUIDE.");
        }
    }

    private string RecordStoreSigningRoundInstruction(
        SigningRoundConfig config)
    {
        if (RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.CrowdPush))
            return SettingsText(
                "人群会把专辑来回推。跟着封面继续签。",
                "THE CROWD WILL SHOVE THE ALBUM SIDE TO SIDE. KEEP UP.");
        if (RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.TableBump))
            return SettingsText(
                "桌子会被反复撞动。抓住两次撞击之间的空档。",
                "THE TABLE WILL KEEP GETTING HIT. USE THE GAPS BETWEEN BUMPS.");
        if (RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.AlbumDrift))
            return SettingsText(
                "专辑会持续向左滑。必须在它移出画面前签完！",
                "THE ALBUM KEEPS SLIDING LEFT. FINISH BEFORE IT LEAVES THE SCREEN!");
        if (RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.AlbumPull))
            return SettingsText(
                "旁边的人会把专辑一直抽出画面。消失前签完！",
                "SOMEBODY WILL KEEP PULLING THE ALBUM OFF-SCREEN. FINISH FIRST!");
        if (RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.CameraFlash))
            return SettingsText(
                "闪光灯会让参考线短暂消失。别停笔。",
                "THE FLASH WILL HIDE THE GUIDE FOR A MOMENT. KEEP DRAWING.");
        if (RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.CrowdShake))
            return SettingsText(
                "别理会头顶不断催促的人群。",
                "IGNORE THE CROWD SHOUTING OVER YOUR HEAD.");
        return RecordStoreSigningRequestInstruction();
    }

    private void DrawRecordStoreSigningCrowdText(SigningRoundConfig config,
        float elapsed)
    {
        var count = config == null ? 0 : config.crowdTextCount;
        var crowdShake = RecordStoreSigningHasDisruption(config,
            SigningDisruptionType.CrowdShake);
        DrawRecordStoreSigningCrowdBurst(config, elapsed, count,
            crowdShake);
    }

    private void DrawRecordStoreSigningCrowdBurst(
        SigningRoundConfig config, float elapsed, int count, bool rush)
    {
        if (config == null || count <= 0) return;
        var messages = new[]
        {
            SettingsText("我等好久了！", "I'VE BEEN WAITING!"),
            SettingsText("可以签我名字吗？", "CAN YOU SIGN MY NAME?"),
            SettingsText("签我的！", "SIGN MINE!"),
            SettingsText("下一个到我！", "ME NEXT!"),
            SettingsText("看这边！", "OVER HERE!"),
            SettingsText("最棒的！", "THE BEST!"),
            SettingsText("太帅了！！", "SO COOL!!")
        };
        var anchors = new[]
        {
            new Rect(24f, 156f, 270f, 54f),
            new Rect(884f, 150f, 270f, 54f),
            new Rect(44f, 282f, 244f, 54f),
            new Rect(898f, 272f, 252f, 54f),
            new Rect(36f, 418f, 252f, 54f),
            new Rect(904f, 340f, 244f, 54f),
            new Rect(64f, 552f, 232f, 54f)
        };
        count = Mathf.Min(count, anchors.Length);
        for (var index = 0; index < count; index++)
        {
            var phaseOffset = RecordStoreSigningHash01(
                config.crowdTextSeed, index * 7) * Mathf.PI * 2f;
            var speed = rush ? 7.5f : 2.1f;
            var wobble = Mathf.Sin(elapsed * speed + phaseOffset) *
                         (rush ? 5f : 2f);
            var rect = anchors[index];
            rect.y += wobble;
            var alpha = rush
                ? .72f + Mathf.PingPong(elapsed * 2.8f + index * .17f,
                    .25f)
                : .72f + Mathf.PingPong(elapsed * .7f + index * .11f,
                    .20f);
            var right = rect.center.x > 590f;
            var style = new GUIStyle(smallStyle)
            {
                alignment = right
                    ? TextAnchor.MiddleRight
                    : TextAnchor.MiddleLeft,
                fontSize = 21 + index % 3 * 2,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Clip
            };
            style.normal.textColor = new Color(1f, .78f, .90f, alpha);
            var oldMatrix = GUI.matrix;
            var rotation = (right ? -1f : 1f) *
                (3f + index % 3 * 1.5f) + (rush ? wobble * .45f : 0f);
            GUIUtility.RotateAroundPivot(rotation, rect.center);
            GUI.Label(rect, messages[index % messages.Length], style);
            GUI.matrix = oldMatrix;
            DrawRecordStoreSigningCrowdAccent(rect, right, index, alpha,
                rush);
        }
    }

    private void DrawRecordStoreSigningCrowdAccent(Rect rect, bool right,
        int index, float alpha, bool rush)
    {
        var color = new Color(1f, .22f, .58f,
            alpha * (rush ? 1f : .88f));
        var underlineY = rect.yMax - 5f;
        var underlineStart = right
            ? new Vector2(rect.xMax - 142f, underlineY)
            : new Vector2(rect.x + 20f, underlineY);
        var underlineEnd = right
            ? new Vector2(rect.xMax - 24f, underlineY - 4f)
            : new Vector2(rect.x + 138f, underlineY - 4f);
        DrawRecordStoreSigningAccentLine(underlineStart, underlineEnd,
            rush ? 4f : 3f, color);

        var inner = right
            ? new Vector2(rect.x - 6f, rect.center.y + 5f)
            : new Vector2(rect.xMax + 6f, rect.center.y + 5f);
        var direction = right ? -1f : 1f;
        DrawRecordStoreSigningAccentLine(inner,
            inner + new Vector2(direction * (24f + index % 2 * 8f), -14f),
            3f, color);
        DrawRecordStoreSigningAccentLine(inner + new Vector2(0f, 15f),
            inner + new Vector2(direction * (18f + index % 3 * 6f), 27f),
            3f, color);

        var doodle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 20 + index % 2 * 3,
            fontStyle = FontStyle.Bold
        };
        doodle.normal.textColor = color;
        var doodleX = right ? rect.x - 52f : rect.xMax + 18f;
        GUI.Label(new Rect(doodleX, rect.y + 4f, 36f, 36f),
            index % 2 == 0 ? "♡" : "✦", doodle);
    }

    private void DrawRecordStoreSigningAccentLine(Vector2 start,
        Vector2 end, float width, Color color)
    {
        var delta = end - start;
        if (delta.sqrMagnitude <= .01f) return;
        var oldMatrix = GUI.matrix;
        GUI.color = color;
        GUIUtility.RotateAroundPivot(
            Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
        GUI.DrawTexture(new Rect(start.x, start.y - width * .5f,
            delta.magnitude, width), whiteTexture);
        GUI.matrix = oldMatrix;
        GUI.color = Color.white;
    }

    private static float RecordStoreSigningHash01(int seed, int channel)
    {
        unchecked
        {
            uint value = (uint)(seed + channel * 374761393);
            value = (value ^ (value >> 13)) * 1274126177u;
            value ^= value >> 16;
            return (value & 0x00ffffffu) / 16777215f;
        }
    }

    private static bool RecordStoreSigningHasDisruption(
        SigningRoundConfig config, SigningDisruptionType disruption)
    {
        return config?.disruptions != null &&
               config.disruptions.Contains(disruption);
    }

    private Vector2 RecordStoreSigningAlbumOffset(SigningRoundConfig config,
        float elapsed)
    {
        var enter = Mathf.Clamp01(elapsed / .34f);
        var offset = new Vector2(-150f * (1f - enter) * (1f - enter), 0f);
        if (RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.CrowdPush) && elapsed > .8f)
            offset += new Vector2(Mathf.Sin(elapsed * 2.8f) * 48f, 0f);
        if (RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.TableBump) &&
            elapsed >= RecordStoreSigningFirstTableBumpAt)
        {
            var cycleTime = Mathf.Repeat(
                elapsed - RecordStoreSigningFirstTableBumpAt,
                RecordStoreSigningTableBumpInterval);
            if (cycleTime < RecordStoreSigningTableBumpDuration)
            {
                var bump = cycleTime /
                           RecordStoreSigningTableBumpDuration;
                // A hard sideways kick followed by a short decaying rebound.
                offset += new Vector2(
                    Mathf.Cos(bump * Mathf.PI * 2.5f) *
                    (1f - bump) * 96f,
                    -Mathf.Sin(bump * Mathf.PI) * 24f);
            }
        }
        if (RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.AlbumDrift))
        {
            var driftElapsed = Mathf.Max(0f,
                elapsed - RecordStoreSigningAlbumDriftStartsAt);
            // Commit to one direction. The album eventually leaves the
            // signing surface, creating a natural deadline.
            offset += new Vector2(
                -driftElapsed * RecordStoreSigningAlbumDriftSpeed, 0f);
        }
        if (RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.AlbumPull))
        {
            var pullElapsed = Mathf.Max(0f,
                elapsed - RecordStoreSigningAlbumPullStartsAt);
            // A steady hand keeps pulling until the whole album is gone.
            offset += new Vector2(
                -pullElapsed * RecordStoreSigningAlbumPullSpeed,
                Mathf.Min(14f, pullElapsed * 2f));
        }
        if (RecordStoreSigningHasDisruption(config,
                SigningDisruptionType.CrowdShake) && elapsed > .7f)
            offset += new Vector2(Mathf.Sin(elapsed * 18f) * 5f,
                Mathf.Cos(elapsed * 15f) * 4f);
        if (recordStoreSigningRoundScoreShown)
        {
            var leave = Mathf.Clamp01((Time.unscaledTime -
                                       recordStoreSigningRoundSubmittedAt -
                                       .82f) / .42f);
            offset += new Vector2(430f * leave * leave, -115f * leave);
        }
        return offset;
    }

    private bool RecordStoreSigningReferenceVisible(SigningRoundConfig config,
        float elapsed)
    {
        if (config.request == SignatureRequestType.MemorySign)
            return RecordStoreSigningMemoryPreviewing(config, elapsed);
        if (Time.unscaledTime < recordStoreSigningReferenceHiddenUntil)
            return false;
        return config.showReference;
    }

    private static bool RecordStoreSigningMemoryPreviewing(
        SigningRoundConfig config, float elapsed)
    {
        return config != null &&
               config.request == SignatureRequestType.MemorySign &&
               elapsed < RecordStoreSigningMemoryPreviewDuration;
    }

    private void DrawRecordStoreSigningForbiddenArea(Rect cover)
    {
        var forbidden = new Rect(cover.x + cover.width * .31f,
            cover.y + cover.height * .16f, cover.width * .38f,
            cover.height * .36f);
        GUI.color = new Color(1f, .08f, .12f, .14f);
        GUI.DrawTexture(forbidden, whiteTexture);
        GUI.color = new Color(1f, .18f, .22f, .85f);
        DrawOutline(forbidden, 3f);
        GUI.color = Color.white;
    }

    private bool RecordStoreSigningTimePressurePreparing(
        SigningRoundConfig config)
    {
        return config != null && config.timeLimit > 0f &&
               Time.unscaledTime < recordStoreSigningRoundStartedAt;
    }

    private void DrawRecordStoreSigningTimePressureReady(
        SigningRoundConfig config)
    {
        if (config == null || config.timeLimit <= 0f) return;

        GUI.color = new Color(.006f, .002f, .014f, .82f);
        GUI.DrawTexture(new Rect(0f, 60f, 1180f, 700f), whiteTexture);
        GUI.color = Color.white;

        var card = new Rect(270f, 218f, 640f, 310f);
        GUI.color = new Color(.025f, .008f, .035f, .98f);
        GUI.DrawTexture(card, whiteTexture);
        GUI.color = new Color(1f, .18f, .30f);
        DrawOutline(card, 5f);
        GUI.color = Color.white;

        var title = RecordStoreSigningTitleStyle(46,
            new Color(1f, .24f, .34f), TextAnchor.MiddleCenter);
        GUI.Label(new Rect(card.x + 30f, card.y + 30f,
            card.width - 60f, 62f),
            SettingsText("限时签名！", "TIMED SIGNING!"), title);

        var timeStyle = RecordStoreSigningTitleStyle(34, acid,
            TextAnchor.MiddleCenter);
        GUI.Label(new Rect(card.x + 30f, card.y + 96f,
            card.width - 60f, 48f), SettingsText(
                $"你只有 {config.timeLimit:0.#} 秒",
                $"YOU HAVE {config.timeLimit:0.#} SECONDS"), timeStyle);

        var body = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 21,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        body.normal.textColor = Color.white;
        GUI.Label(new Rect(card.x + 55f, card.y + 154f,
            card.width - 110f, 68f), SettingsText(
                "先看清蓝色轨迹。\n提示结束后才开始倒计时。",
                "STUDY THE BLUE GUIDE.\nTHE TIMER STARTS AFTER THIS WARNING."),
            body);

        var ready = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 25,
            fontStyle = FontStyle.Bold
        };
        ready.normal.textColor = beatLavender;
        GUI.Label(new Rect(card.x + 40f, card.yMax - 68f,
            card.width - 80f, 38f),
            SettingsText("准备……", "GET READY..."), ready);
    }

    private void DrawRecordStoreSigningDisruptionStatus(Rect rect,
        SigningRoundConfig config, float elapsed)
    {
        var message = "";
        var timePressure = RecordStoreSigningHasDisruption(config,
            SigningDisruptionType.TimePressure);
        if (timePressure)
            message = RecordStoreSigningTimePressurePreparing(config)
                ? SettingsText("限时挑战准备中", "TIMED CHALLENGE READY")
                : SettingsText(
                    $"剩余 {Mathf.Max(0f, config.timeLimit - elapsed):0.0} 秒",
                    $"{Mathf.Max(0f, config.timeLimit - elapsed):0.0}s LEFT");
        else if (RecordStoreSigningMemoryPreviewing(config, elapsed))
            message = SettingsText("记住蓝色签名……", "MEMORIZE THE BLUE SIGNATURE...");
        else if (RecordStoreSigningHasDisruption(config,
                     SigningDisruptionType.CrowdPush))
            message = SettingsText("人群挤过来了！",
                "THE CROWD IS PUSHING!");
        else if (RecordStoreSigningHasDisruption(config,
                     SigningDisruptionType.TableBump))
            message = elapsed > RecordStoreSigningFirstTableBumpAt - .1f
                ? SettingsText("嘿——小心点！", "HEY— WATCH IT!") : "";
        else if (RecordStoreSigningHasDisruption(config,
                     SigningDisruptionType.AlbumDrift))
            message = SettingsText("我拿不稳了！",
                "I CAN'T HOLD IT STILL!");
        else if (RecordStoreSigningHasDisruption(config,
                     SigningDisruptionType.AlbumPull))
            message = SettingsText("等等——我还没签完！",
                "WAIT— I'M NOT DONE!");
        else if (RecordStoreSigningHasDisruption(config,
                     SigningDisruptionType.CameraFlash))
            message = RecordStoreSigningCameraFlashCycle(elapsed) >= 0 &&
                      Mathf.Repeat(
                          elapsed - RecordStoreSigningFirstCameraFlashAt,
                          RecordStoreSigningCameraFlashInterval) < .65f
                ? SettingsText("＊闪光灯！＊", "*FLASH!*") : "";
        else if (RecordStoreSigningHasDisruption(config,
                     SigningDisruptionType.CrowdShake))
            message = SettingsText("所有人都在喊！",
                "EVERYONE'S SHOUTING!");
        if (string.IsNullOrEmpty(message)) return;
        if (timePressure)
        {
            GUI.color = new Color(1f, .04f, .10f, .17f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = new Color(1f, .20f, .28f, .92f);
            DrawOutline(rect, 2f);
            GUI.color = Color.white;
        }
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = timePressure ? 22 : 16,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        style.normal.textColor = new Color(1f, .42f, .50f);
        GUI.Label(rect, message, style);
    }

    private void UpdateRecordStoreSigningTimedEvents(
        SigningRoundConfig config, float elapsed)
    {
        if (!recordStoreSigningRoundScoreShown)
        {
            if (RecordStoreSigningHasDisruption(config,
                    SigningDisruptionType.TableBump) &&
                elapsed >= RecordStoreSigningFirstTableBumpAt)
            {
                var bumpCycle = Mathf.FloorToInt(
                    (elapsed - RecordStoreSigningFirstTableBumpAt) /
                    RecordStoreSigningTableBumpInterval);
                if (bumpCycle > recordStoreSigningLastBumpSfxCycle)
                {
                    recordStoreSigningLastBumpSfxCycle = bumpCycle;
                    PlayReleaseSfx(
                        recordStoreSigningBumpClip ?? releaseTickClip,
                        .82f, .48f);
                }
            }
            if (RecordStoreSigningHasDisruption(config,
                    SigningDisruptionType.CameraFlash))
            {
                var flashCycle = RecordStoreSigningCameraFlashCycle(elapsed);
                if (flashCycle > recordStoreSigningLastFlashCycle)
                {
                    recordStoreSigningLastFlashCycle = flashCycle;
                    recordStoreSigningFlashSfxPlayed = true;
                    recordStoreSigningFlashUntil =
                        Time.unscaledTime + .12f;
                    recordStoreSigningReferenceHiddenUntil =
                        Time.unscaledTime +
                        RecordStoreSigningReferenceHiddenDuration;
                    PlayReleaseSfx(recordStoreSigningShutterClip ??
                        releaseRevealClip, 1f, .62f);
                }
            }
            if (config.timeLimit > 0f && elapsed >= config.timeLimit)
                SubmitRecordStoreSigningRound();
            else if ((RecordStoreSigningHasDisruption(config,
                          SigningDisruptionType.AlbumDrift) ||
                      RecordStoreSigningHasDisruption(config,
                          SigningDisruptionType.AlbumPull)) &&
                     330f + RecordStoreSigningPlayAreaSize +
                     RecordStoreSigningAlbumOffset(config, elapsed).x <= 0f)
                SubmitRecordStoreSigningRound();
            return;
        }

        var submittedElapsed = Time.unscaledTime -
                               recordStoreSigningRoundSubmittedAt;
        if (submittedElapsed >= .82f &&
            !recordStoreSigningSlideOutSfxPlayed)
        {
            recordStoreSigningSlideOutSfxPlayed = true;
            PlayReleaseSfx(recordStoreSigningSlideClip ?? releaseTickClip,
                1.22f, .26f);
        }
        if (submittedElapsed < 1.28f)
            return;
        if (recordStoreSigningRoundIndex >= RecordStoreSigningRoundCount - 1)
            CompleteRecordStoreSigningEvent();
        else
            BeginRecordStoreSigningRound(recordStoreSigningRoundIndex + 1);
    }

    private string RecordStoreSigningScoreGrade(int score)
    {
        if (score >= 90) return SettingsText("干净利落", "CLEAN");
        if (score >= 75) return SettingsText("漂亮", "NICE");
        if (score >= 55) return SettingsText("差不多了", "CLOSE ENOUGH");
        return SettingsText("限量版", "LIMITED EDITION");
    }

    private static int RecordStoreSigningFanBonus(int score)
    {
        if (score >= 95) return 50;
        if (score >= 85) return 40;
        if (score >= 70) return 30;
        if (score >= 50) return 20;
        return 10;
    }

    private void HideRecordStoreSigningDrawingLayer()
    {
        if (recordStoreSigningDrawingLayer != null)
            recordStoreSigningDrawingLayer.Hide();
    }

    private static Vector2 RecordStoreSignatureNormalizedPoint(Rect area,
        Vector2 guiPoint)
    {
        var raw = RecordStoreSignatureUnclampedPoint(area, guiPoint);
        return new Vector2(Mathf.Clamp01(raw.x), Mathf.Clamp01(raw.y));
    }

    private static Vector2 RecordStoreSignatureUnclampedPoint(Rect area,
        Vector2 guiPoint)
    {
        if (area.width <= 0f || area.height <= 0f) return Vector2.zero;
        return new Vector2(
            (guiPoint.x - area.x) / area.width,
            (guiPoint.y - area.y) / area.height);
    }

    private void ClearRecordStoreSignatureAttempt()
    {
        StopRecordStoreSigningPenLoop();
        if (recordStoreSigningDrawingLayer != null)
            recordStoreSigningDrawingLayer.Clear();
        recordStoreSigningActiveImGuiStroke = null;
        recordStoreSigningImGuiDrawing = false;
        recordStoreSignatureAttempt.Clear();
        recordStoreSigningFirstStrokeAt = 0f;
    }

    private void HandleRecordStoreSigningImGuiInput(Rect albumRect,
        bool inputEnabled)
    {
        var current = Event.current;
        if (current == null) return;
        if (!inputEnabled)
        {
            StopRecordStoreSigningPenLoop();
            recordStoreSigningActiveImGuiStroke = null;
            recordStoreSigningImGuiDrawing = false;
            return;
        }

        var mouse = current.mousePosition;
        if (current.type == EventType.MouseDown && current.button == 0)
        {
            if (!albumRect.Contains(mouse)) return;
            var config = recordStorePage == RecordStorePageSigningEvent
                ? CurrentRecordStoreSigningRound()
                : null;
            if (config != null && config.oneStrokeOnly &&
                recordStoreSignatureAttempt.Count > 0) return;
            recordStoreSigningActiveImGuiStroke = new SignatureStroke();
            recordStoreSignatureAttempt.Add(
                recordStoreSigningActiveImGuiStroke);
            AddRecordStoreSigningImGuiPoint(albumRect, mouse);
            recordStoreSigningImGuiDrawing = true;
            if (recordStoreSigningFirstStrokeAt <= 0f)
                recordStoreSigningFirstStrokeAt = Time.unscaledTime;
            StartRecordStoreSigningPenLoop();
            current.Use();
            GUI.changed = true;
            return;
        }

        if (current.type == EventType.MouseDrag && current.button == 0 &&
            recordStoreSigningImGuiDrawing)
        {
            if (albumRect.Contains(mouse))
                AddRecordStoreSigningImGuiPoint(albumRect, mouse);
            current.Use();
            GUI.changed = true;
            return;
        }

        if (current.type != EventType.MouseUp || current.button != 0 ||
            !recordStoreSigningImGuiDrawing) return;
        if (albumRect.Contains(mouse))
            AddRecordStoreSigningImGuiPoint(albumRect, mouse);
        StopRecordStoreSigningPenLoop();
        recordStoreSigningActiveImGuiStroke = null;
        recordStoreSigningImGuiDrawing = false;
        current.Use();
        GUI.changed = true;
        var roundConfig = recordStorePage == RecordStorePageSigningEvent
            ? CurrentRecordStoreSigningRound()
            : null;
        if (roundConfig != null && roundConfig.oneStrokeOnly)
            SubmitRecordStoreSigningRound();
    }

    private void AddRecordStoreSigningImGuiPoint(Rect albumRect,
        Vector2 guiPoint)
    {
        if (recordStoreSigningActiveImGuiStroke == null) return;
        var localPoint = guiPoint - albumRect.position;
        var points = recordStoreSigningActiveImGuiStroke.points;
        if (points.Count == 0 ||
            (points[points.Count - 1] - localPoint).sqrMagnitude > .01f)
            points.Add(localPoint);
    }

    // Live points stay in AlbumRect local coordinates. Rendering performs the
    // single required local-to-current-IMGUI translation after the cover.
    private void DrawRecordStoreLiveSignatureStrokes(Rect area,
        List<SignatureStroke> strokes, Color color, float width)
    {
        if (Event.current == null || Event.current.type != EventType.Repaint ||
            strokes == null) return;
        var savedColor = GUI.color;
        GUI.color = color;
        for (var strokeIndex = 0; strokeIndex < strokes.Count; strokeIndex++)
        {
            var points = strokes[strokeIndex]?.points;
            if (points == null || points.Count == 0) continue;
            if (points.Count == 1)
            {
                var point = RecordStoreSignatureLocalAreaPoint(
                    area, points[0]);
                GUI.DrawTexture(new Rect(point.x - width * .5f,
                    point.y - width * .5f, width, width), whiteTexture);
                continue;
            }
            for (var pointIndex = 1; pointIndex < points.Count; pointIndex++)
                DrawRecordStoreLiveSignatureSegment(
                    RecordStoreSignatureLocalAreaPoint(area,
                        points[pointIndex - 1]),
                    RecordStoreSignatureLocalAreaPoint(
                        area, points[pointIndex]),
                    width);
        }
        GUI.color = savedColor;
    }

    private void DrawRecordStoreNormalizedSignatureStrokes(Rect area,
        List<SignatureStroke> strokes, Color color, float width)
    {
        if (Event.current == null || Event.current.type != EventType.Repaint ||
            strokes == null) return;
        var savedColor = GUI.color;
        GUI.color = color;
        for (var strokeIndex = 0; strokeIndex < strokes.Count; strokeIndex++)
        {
            var points = strokes[strokeIndex]?.points;
            if (points == null || points.Count == 0) continue;
            if (points.Count == 1)
            {
                var point = RecordStoreSignatureAreaPoint(area, points[0]);
                GUI.DrawTexture(new Rect(point.x - width * .5f,
                    point.y - width * .5f, width, width), whiteTexture);
                continue;
            }
            for (var pointIndex = 1; pointIndex < points.Count; pointIndex++)
                DrawRecordStoreLiveSignatureSegment(
                    RecordStoreSignatureAreaPoint(area,
                        points[pointIndex - 1]),
                    RecordStoreSignatureAreaPoint(area, points[pointIndex]),
                    width);
        }
        GUI.color = savedColor;
    }

    private void DrawRecordStoreLiveSignatureSegment(Vector2 start,
        Vector2 end, float width)
    {
        var delta = end - start;
        var length = delta.magnitude;
        var spacing = Mathf.Max(1f, width * .5f);
        var steps = Mathf.Max(1, Mathf.CeilToInt(length / spacing));
        for (var index = 0; index <= steps; index++)
        {
            var point = Vector2.Lerp(start, end, index / (float)steps);
            GUI.DrawTexture(new Rect(point.x - width * .5f,
                point.y - width * .5f, width, width), whiteTexture);
        }
    }

    private static int RecordStoreSigningCameraFlashCycle(float elapsed)
    {
        if (elapsed < RecordStoreSigningFirstCameraFlashAt) return -1;
        return Mathf.FloorToInt(
            (elapsed - RecordStoreSigningFirstCameraFlashAt) /
            RecordStoreSigningCameraFlashInterval);
    }

    private static Vector2 RecordStoreSignatureLocalAreaPoint(Rect area,
        Vector2 localPoint)
    {
        return area.position + localPoint;
    }

    private static Vector2 RecordStoreSignatureAreaPoint(Rect area,
        Vector2 normalized)
    {
        return new Vector2(area.x + normalized.x * area.width,
            area.y + normalized.y * area.height);
    }

    private static List<SignatureStroke>
        ConvertRecordStoreLocalSignatureToNormalized(
            List<SignatureStroke> source, float width, float height)
    {
        var result = new List<SignatureStroke>();
        if (source == null || width <= 0f || height <= 0f) return result;
        for (var strokeIndex = 0; strokeIndex < source.Count; strokeIndex++)
        {
            var sourceStroke = source[strokeIndex];
            if (sourceStroke?.points == null) continue;
            var stroke = new SignatureStroke();
            for (var pointIndex = 0;
                 pointIndex < sourceStroke.points.Count; pointIndex++)
            {
                var point = sourceStroke.points[pointIndex];
                stroke.points.Add(new Vector2(point.x / width,
                    point.y / height));
            }
            result.Add(stroke);
        }
        return result;
    }

    private static int RecordStoreSignaturePointCount(
        List<SignatureStroke> strokes)
    {
        if (strokes == null) return 0;
        var count = 0;
        for (var index = 0; index < strokes.Count; index++)
            if (strokes[index]?.points != null)
                count += strokes[index].points.Count;
        return count;
    }

    private static PlayerSignatureTemplate NormalizeRecordStoreSignature(
        List<SignatureStroke> source)
    {
        if (RecordStoreSignaturePointCount(source) == 0) return null;
        var bounds = RecordStoreSignatureBounds(source);
        var largest = Mathf.Max(bounds.width, bounds.height);
        if (largest <= .0001f) return null;
        var scale = .62f / largest;
        var result = new PlayerSignatureTemplate();
        for (var strokeIndex = 0; strokeIndex < source.Count; strokeIndex++)
        {
            var sourceStroke = source[strokeIndex];
            if (sourceStroke?.points == null) continue;
            var stroke = new SignatureStroke();
            for (var index = 0; index < sourceStroke.points.Count; index++)
                stroke.points.Add((sourceStroke.points[index] -
                    bounds.center) * scale + Vector2.one * .5f);
            result.strokes.Add(stroke);
        }
        result.normalizedBounds = RecordStoreSignatureBounds(result.strokes);
        return result;
    }

    private static List<SignatureStroke> TransformRecordStoreSignature(
        List<SignatureStroke> source, float scale, float rotationDegrees,
        Vector2 targetPosition = default)
    {
        var result = new List<SignatureStroke>();
        if (source == null) return result;
        var radians = rotationDegrees * Mathf.Deg2Rad;
        var cosine = Mathf.Cos(radians);
        var sine = Mathf.Sin(radians);
        for (var strokeIndex = 0; strokeIndex < source.Count; strokeIndex++)
        {
            var sourceStroke = source[strokeIndex];
            if (sourceStroke?.points == null) continue;
            var stroke = new SignatureStroke();
            for (var index = 0; index < sourceStroke.points.Count; index++)
            {
                var centered = (sourceStroke.points[index] -
                                Vector2.one * .5f) * scale;
                stroke.points.Add(new Vector2(
                    centered.x * cosine - centered.y * sine,
                    centered.x * sine + centered.y * cosine) +
                    Vector2.one * .5f + targetPosition);
            }
            result.Add(stroke);
        }
        return result;
    }

    private static float RecordStoreSignatureTotalLength(
        List<SignatureStroke> strokes)
    {
        var length = 0f;
        if (strokes == null) return length;
        for (var strokeIndex = 0; strokeIndex < strokes.Count; strokeIndex++)
        {
            var points = strokes[strokeIndex]?.points;
            if (points == null) continue;
            for (var index = 1; index < points.Count; index++)
                length += Vector2.Distance(points[index - 1], points[index]);
        }
        return length;
    }

    private static int ScoreRecordStoreSignatureStyle(
        PlayerSignatureTemplate template, List<SignatureStroke> attempt)
    {
        var normalized = NormalizeRecordStoreSignature(attempt);
        if (template == null || normalized == null) return 0;
        var coverage = RecordStoreSignatureCoverageSimilarity(
            template.strokes, normalized.strokes);
        var shape = RecordStoreSignatureShapeSimilarity(
            template.strokes, normalized.strokes);
        return Mathf.Clamp(Mathf.RoundToInt(
            (coverage * .45f + shape * .55f) * 100f), 0, 100);
    }

    private static int ScoreRecordStoreSignatureRequest(
        PlayerSignatureTemplate template, List<SignatureStroke> attempt,
        SigningRoundConfig config)
    {
        if (template == null || config == null ||
            RecordStoreSignaturePointCount(attempt) < 2) return 0;
        if (config.request == SignatureRequestType.OneStroke)
        {
            var strokeCount = 0;
            for (var index = 0; index < attempt.Count; index++)
                if (attempt[index]?.points != null &&
                    attempt[index].points.Count > 1) strokeCount++;
            return strokeCount == 1 ? 100 : Mathf.Max(15, 100 -
                Mathf.Abs(strokeCount - 1) * 45);
        }
        if (config.request == SignatureRequestType.AvoidFace)
        {
            var forbidden = new Rect(.31f, .16f, .38f, .36f);
            var total = 0;
            var inside = 0;
            for (var strokeIndex = 0; strokeIndex < attempt.Count;
                 strokeIndex++)
            {
                var points = attempt[strokeIndex]?.points;
                if (points == null) continue;
                for (var index = 0; index < points.Count; index++)
                {
                    total++;
                    if (forbidden.Contains(points[index])) inside++;
                }
            }
            return total <= 0 ? 0 : Mathf.Clamp(
                Mathf.RoundToInt(100f - inside / (float)total * 150f),
                0, 100);
        }
        if (config.request == SignatureRequestType.MemorySign)
            return ScoreRecordStoreSignatureStyle(template, attempt);

        var target = TransformRecordStoreSignature(template.strokes,
            config.targetScale, config.targetRotation, config.targetPosition);
        var targetBounds = RecordStoreSignatureBounds(target);
        var attemptBounds = RecordStoreSignatureBounds(attempt);
        var size = RecordStoreSignatureSizeSimilarity(targetBounds,
            attemptBounds);
        var rotation = RecordStoreSignatureRotationSimilarity(target, attempt);
        var position = Mathf.Clamp01(1f - Vector2.Distance(
            targetBounds.center, attemptBounds.center) / .38f);
        float result;
        switch (config.request)
        {
            case SignatureRequestType.Big:
            case SignatureRequestType.Small:
                result = size * .75f + position * .25f;
                break;
            case SignatureRequestType.BottomRight:
            case SignatureRequestType.TopLeft:
                result = position * .80f + size * .20f;
                break;
            case SignatureRequestType.RotateLeft:
            case SignatureRequestType.RotateRight:
            case SignatureRequestType.Vertical:
            case SignatureRequestType.UpsideDown:
                result = rotation * .80f + size * .20f;
                break;
            default:
                result = (size + rotation + position) / 3f;
                break;
        }
        return Mathf.Clamp(Mathf.RoundToInt(result * 100f), 0, 100);
    }

    private static int ScoreRecordStoreSignatureSpeed(float seconds)
    {
        if (seconds <= 6f) return 100;
        if (seconds <= 18f)
            return Mathf.RoundToInt(Mathf.Lerp(100f, 55f,
                (seconds - 6f) / 12f));
        return Mathf.RoundToInt(Mathf.Lerp(55f, 25f,
            Mathf.Clamp01((seconds - 18f) / 18f)));
    }

    private static int ScoreRecordStoreSignature(
        PlayerSignatureTemplate template, List<SignatureStroke> attempt,
        float targetScale, float targetRotation)
    {
        if (template == null || RecordStoreSignaturePointCount(attempt) < 2)
            return 0;
        var target = TransformRecordStoreSignature(template.strokes,
            targetScale, targetRotation);
        var targetBounds = RecordStoreSignatureBounds(target);
        var attemptBounds = RecordStoreSignatureBounds(attempt);
        var sizeScore = RecordStoreSignatureSizeSimilarity(
            targetBounds, attemptBounds) * 25f;
        var rotationScore = RecordStoreSignatureRotationSimilarity(
            target, attempt) * 25f;
        var coverageScore = RecordStoreSignatureCoverageSimilarity(
            target, attempt) * 25f;
        var shapeScore = RecordStoreSignatureShapeSimilarity(
            target, attempt) * 25f;
        return Mathf.Clamp(Mathf.RoundToInt(sizeScore + rotationScore +
            coverageScore + shapeScore), 0, 100);
    }

    private static Rect RecordStoreSignatureBounds(
        List<SignatureStroke> strokes)
    {
        var min = new Vector2(float.MaxValue, float.MaxValue);
        var max = new Vector2(float.MinValue, float.MinValue);
        var found = false;
        if (strokes != null)
            for (var strokeIndex = 0; strokeIndex < strokes.Count;
                 strokeIndex++)
            {
                var stroke = strokes[strokeIndex];
                if (stroke?.points == null) continue;
                for (var index = 0; index < stroke.points.Count; index++)
                {
                    min = Vector2.Min(min, stroke.points[index]);
                    max = Vector2.Max(max, stroke.points[index]);
                    found = true;
                }
            }
        return found ? Rect.MinMaxRect(min.x, min.y, max.x, max.y) :
            new Rect();
    }

    private static float RecordStoreSignatureSizeSimilarity(Rect target,
        Rect attempt)
    {
        var width = RecordStoreSignatureMetricSimilarity(
            target.width, attempt.width);
        var height = RecordStoreSignatureMetricSimilarity(
            target.height, attempt.height);
        var area = RecordStoreSignatureMetricSimilarity(
            target.width * target.height,
            attempt.width * attempt.height);
        return (width + height + area) / 3f;
    }

    private static float RecordStoreSignatureMetricSimilarity(float target,
        float attempt)
    {
        var error = Mathf.Abs(attempt - target) /
                    Mathf.Max(.001f, target);
        if (error <= .15f) return 1f;
        if (error >= .60f) return 0f;
        return 1f - (error - .15f) / .45f;
    }

    private static float RecordStoreSignatureRotationSimilarity(
        List<SignatureStroke> target, List<SignatureStroke> attempt)
    {
        var targetDirection = RecordStoreSignatureDirection(target);
        var attemptDirection = RecordStoreSignatureDirection(attempt);
        if (targetDirection.sqrMagnitude < .0001f ||
            attemptDirection.sqrMagnitude < .0001f) return .5f;
        var targetAngle = Mathf.Atan2(targetDirection.y,
            targetDirection.x) * Mathf.Rad2Deg;
        var attemptAngle = Mathf.Atan2(attemptDirection.y,
            attemptDirection.x) * Mathf.Rad2Deg;
        var error = Mathf.Abs(Mathf.DeltaAngle(targetAngle, attemptAngle));
        if (error <= 10f) return 1f;
        return Mathf.Clamp01(1f - (error - 10f) / 80f);
    }

    private static Vector2 RecordStoreSignatureDirection(
        List<SignatureStroke> strokes)
    {
        Vector2 first = default;
        Vector2 last = default;
        var found = false;
        if (strokes != null)
            for (var strokeIndex = 0; strokeIndex < strokes.Count;
                 strokeIndex++)
            {
                var stroke = strokes[strokeIndex];
                if (stroke?.points == null || stroke.points.Count == 0)
                    continue;
                if (!found)
                {
                    first = stroke.points[0];
                    found = true;
                }
                last = stroke.points[stroke.points.Count - 1];
            }
        return found ? last - first : Vector2.zero;
    }

    private static float RecordStoreSignatureCoverageSimilarity(
        List<SignatureStroke> target, List<SignatureStroke> attempt)
    {
        var targetCells = RecordStoreSignatureRasterize(target);
        var attemptCells = RecordStoreSignatureRasterize(attempt);
        if (targetCells.Count == 0 || attemptCells.Count == 0) return 0f;
        var intersection = 0;
        foreach (var cell in targetCells)
            if (attemptCells.Contains(cell)) intersection++;
        var union = targetCells.Count + attemptCells.Count - intersection;
        return union <= 0 ? 0f : intersection / (float)union;
    }

    private static HashSet<int> RecordStoreSignatureRasterize(
        List<SignatureStroke> strokes)
    {
        var result = new HashSet<int>();
        if (strokes == null) return result;
        for (var strokeIndex = 0; strokeIndex < strokes.Count;
             strokeIndex++)
        {
            var stroke = strokes[strokeIndex];
            if (stroke?.points == null) continue;
            for (var index = 0; index < stroke.points.Count; index++)
            {
                var start = index == 0 ? stroke.points[index] :
                    stroke.points[index - 1];
                var end = stroke.points[index];
                var steps = Mathf.Max(1, Mathf.CeilToInt(
                    Vector2.Distance(start, end) *
                    RecordStoreSignatureGridSize * 2f));
                for (var step = 0; step <= steps; step++)
                    RecordStoreSignatureMarkCells(result,
                        Vector2.Lerp(start, end, step / (float)steps));
            }
        }
        return result;
    }

    private static void RecordStoreSignatureMarkCells(HashSet<int> cells,
        Vector2 point)
    {
        var x = Mathf.Clamp(Mathf.FloorToInt(point.x *
            RecordStoreSignatureGridSize), 0,
            RecordStoreSignatureGridSize - 1);
        var y = Mathf.Clamp(Mathf.FloorToInt(point.y *
            RecordStoreSignatureGridSize), 0,
            RecordStoreSignatureGridSize - 1);
        for (var offsetY = -1; offsetY <= 1; offsetY++)
            for (var offsetX = -1; offsetX <= 1; offsetX++)
            {
                var cellX = x + offsetX;
                var cellY = y + offsetY;
                if (cellX < 0 || cellY < 0 ||
                    cellX >= RecordStoreSignatureGridSize ||
                    cellY >= RecordStoreSignatureGridSize) continue;
                cells.Add(cellY * RecordStoreSignatureGridSize + cellX);
            }
    }

    private static float RecordStoreSignatureShapeSimilarity(
        List<SignatureStroke> target, List<SignatureStroke> attempt)
    {
        var targetPoints = RecordStoreSignatureResample(target,
            RecordStoreSignatureResampleCount);
        var attemptPoints = RecordStoreSignatureResample(attempt,
            RecordStoreSignatureResampleCount);
        if (targetPoints.Count == 0 || attemptPoints.Count == 0) return 0f;
        var count = Mathf.Min(targetPoints.Count, attemptPoints.Count);
        var distance = 0f;
        for (var index = 0; index < count; index++)
            distance += Vector2.Distance(targetPoints[index],
                attemptPoints[index]);
        distance /= Mathf.Max(1, count);
        return Mathf.Clamp01(1f - distance / .25f);
    }

    private static List<Vector2> RecordStoreSignatureResample(
        List<SignatureStroke> strokes, int count)
    {
        var source = new List<Vector2>();
        if (strokes != null)
            for (var strokeIndex = 0; strokeIndex < strokes.Count;
                 strokeIndex++)
            {
                var stroke = strokes[strokeIndex];
                if (stroke?.points != null)
                    source.AddRange(stroke.points);
            }
        var result = new List<Vector2>();
        if (source.Count == 0 || count <= 0) return result;
        if (source.Count == 1)
        {
            for (var index = 0; index < count; index++)
                result.Add(source[0]);
            return result;
        }
        var cumulative = new float[source.Count];
        for (var index = 1; index < source.Count; index++)
            cumulative[index] = cumulative[index - 1] +
                                Vector2.Distance(source[index - 1],
                                    source[index]);
        var total = cumulative[cumulative.Length - 1];
        if (total <= .0001f) return result;
        var segment = 1;
        for (var sample = 0; sample < count; sample++)
        {
            var distance = total * sample / Mathf.Max(1f, count - 1f);
            while (segment < cumulative.Length - 1 &&
                   cumulative[segment] < distance) segment++;
            var startDistance = cumulative[segment - 1];
            var length = Mathf.Max(.0001f,
                cumulative[segment] - startDistance);
            result.Add(Vector2.Lerp(source[segment - 1], source[segment],
                Mathf.Clamp01((distance - startDistance) / length)));
        }
        return result;
    }
}
