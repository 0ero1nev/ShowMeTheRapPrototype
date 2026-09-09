using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rebuilds the fixed-layout room from RoomState. Visual placement is authored
/// in source-image pixels, so changing aspect fit or canvas size cannot move an
/// object relative to the static background.
/// </summary>
public sealed class ModularRoomController : MonoBehaviour
{
    private const string PlacementSaveKey =
        "ShowMeTheRap.RoomPlacementEdit.v1";
    public const string CatPlacementKey = "CatSlot";
    public const string MidiPlacementKey = "MidiSlot";
    public const string ChairPlacementKey = "DecorChairOffice";
    public const string CollectionShelfPlacementKey =
        "CollectionShelfSlot";
    public const string ReleaseShelfDisplayPlacementKey =
        "ReleaseShelfDisplay";
    public const string SfxShelfDisplayPlacementKey =
        "SfxShelfDisplay";
    public const string VoiceChangerPlacementKey =
        "VoiceChangerDevice";
    public const float SourceWidth = 1563f;
    public const float SourceHeight = 1006f;
    public const float DeskSurfaceLeft = 213f;
    public const float DeskSurfaceRight = 1063f;
    public const float DeskSurfaceBackY = 548f;
    public const float DeskSurfaceFrontY = 618f;
    public const float FloorSurfaceLeft = 70f;
    public const float FloorSurfaceRight = 1090f;
    public const float FloorSurfaceY = 850f;

    [SerializeField] private bool roomPlacementDebug;

    private readonly Dictionary<string, EquipmentDefinition> definitions =
        new Dictionary<string, EquipmentDefinition>(StringComparer.Ordinal);
    private readonly Dictionary<string, RoomEquipmentSlot> slots =
        new Dictionary<string, RoomEquipmentSlot>(StringComparer.Ordinal);
    private readonly Dictionary<string, RoomDecorationPlacement> decorations =
        new Dictionary<string, RoomDecorationPlacement>(StringComparer.Ordinal);

    private Transform roomRoot;
    private Transform floorSlotsRoot;
    private Transform deskSlotsRoot;
    private Transform interactionRoot;
    private RoomState state = new RoomState();
    private bool initialized;
    private bool hasCatPlacementOverride;
    private Vector2 catRuntimeAnchor;
    private float catRuntimeScale = 1f;
    private int catRuntimeSortingOrder;
    private bool catEditHidden;
    private bool hasReleaseShelfDisplayOverride;
    private Vector2 releaseShelfDisplayRuntimePosition;
    private float releaseShelfDisplayRuntimeScale = 1f;
    private int releaseShelfDisplayRuntimeSortingOrder = 100;
    private bool releaseShelfDisplayHidden;
    private bool hasSfxShelfDisplayOverride;
    private Vector2 sfxShelfDisplayRuntimePosition;
    private float sfxShelfDisplayRuntimeScale = 1f;
    private int sfxShelfDisplayRuntimeSortingOrder = 99;
    private bool sfxShelfDisplayHidden;
    private bool hasVoiceChangerPlacementOverride;
    private Vector2 voiceChangerRuntimePosition;
    private float voiceChangerRuntimeScale = 1f;
    private int voiceChangerRuntimeSortingOrder = 35;
    private bool voiceChangerEditHidden;

    public Texture2D StaticBackground { get; private set; }
    public Texture2D[] CatIdleFrames { get; private set; }
    public Texture2D CatShadowTexture { get; private set; }
    public Texture2D ContactShadowTexture => CatShadowTexture;
    public Texture2D LampTexture { get; private set; }
    public RoomState CurrentState => state;
    public bool RoomPlacementDebug
    {
        get => roomPlacementDebug;
        set => roomPlacementDebug = value;
    }
    public bool ShowRoomPlacementDebug
    {
        get => RoomPlacementDebug;
        set => RoomPlacementDebug = value;
    }
    public bool RuntimeDataReady => initialized && roomRoot != null &&
                                    definitions.Count > 0 &&
                                    slots.Count > 0 &&
                                    decorations.Count > 0 &&
                                    StaticBackground != null;
    public bool PlacementsLocked => true;
    public bool HasEditablePlacements => true;
    public Rect DeskSurfaceSourcePixelRect => Rect.MinMaxRect(
        DeskSurfaceLeft, DeskSurfaceBackY, DeskSurfaceRight,
        DeskSurfaceFrontY);
    public ResolvedRoomPlacement CatResolvedPlacement =>
        ResolveCatPlacement();
    public Rect CatSpriteSourcePixelRect =>
        CatResolvedPlacement.visualRect;
    public Rect CatShadowSourcePixelRect =>
        CatResolvedPlacement.shadowRect;
    public Rect CatHotspotSourcePixelRect =>
        CatResolvedPlacement.hotspotRect;
    public Vector2 CatAnchorPoint => CatResolvedPlacement.slotAnchor;
    public Vector2 CatContactPoint =>
        CatResolvedPlacement.spriteContactPoint;
    public float CatResolvedScale => CatResolvedPlacement.scale;
    public int CatSortingOrder => CatResolvedPlacement.sortingOrder;
    public Rect CatVisualSafeRect => CatSlotPlacement().visualSafeRect;
    public bool CatEditHidden => catEditHidden;
    public Rect MonitorScreenSourcePixelRect
    {
        get
        {
            var computer = GetSlot("ComputerSlot");
            if (computer == null) return new Rect(502f, 435f, 174f, 94f);
            var body = computer.SourcePixelRect;
            return new Rect(body.x + body.width * (27f / 230f),
                body.y + body.height * (12f / 167f),
                body.width * (174f / 230f),
                body.height * (94f / 167f));
        }
    }
    public Rect LampSourcePixelRect => new Rect(265f, 95f, 150f, 159f);
    public Rect ReleaseShelfDisplaySourcePixelRect =>
        ResolveReleaseShelfDisplay().visualRect;
    public Rect SfxShelfDisplaySourcePixelRect =>
        ResolveSfxShelfDisplay().visualRect;

    private void Awake() => Initialize();

    private void OnEnable() => Initialize();

    public void Initialize()
    {
        // Script hot reload rebuilds non-serialized dictionaries without
        // replaying Awake. Treat missing runtime caches as uninitialized even
        // if Unity happened to preserve the old flag.
        if (RuntimeDataReady) return;
        initialized = true;
        EnsureHierarchy();
        LoadVisualResources();
        LoadDecorations();
        LoadDefinitions();
        EnsureSlots();
        ApplyState(state);
        if (Application.isPlaying)
            LoadPlacementEdits();
    }

    public RoomEquipmentSlot GetSlot(string slotName)
    {
        RoomEquipmentSlot slot;
        return slots.TryGetValue(slotName, out slot) ? slot : null;
    }

    public RoomEquipmentSlot[] GetPlacementSlots()
    {
        var result = new RoomEquipmentSlot[slots.Count];
        var index = 0;
        foreach (var pair in slots) result[index++] = pair.Value;
        Array.Sort(result, (left, right) =>
            left.ResolvedSortingOrder.CompareTo(right.ResolvedSortingOrder));
        return result;
    }

    public Texture2D GetDecorationTexture(string key)
    {
        RoomDecorationPlacement decoration;
        return decorations.TryGetValue(key ?? "", out decoration)
            ? decoration.texture : null;
    }

    public RoomPlacementEditItem[] GetPlacementEditItems()
    {
        var result = new List<RoomPlacementEditItem>();
        foreach (var pair in slots)
        {
            var slot = pair.Value;
            if (slot == null || slot.CurrentDefinition == null) continue;
            result.Add(new RoomPlacementEditItem
            {
                key = pair.Key,
                assetId = slot.CurrentEquipmentId,
                visualRect = slot.SourcePixelRect,
                position = slot.AnchorPoint,
                scale = slot.ResolvedScale,
                sortingOrder = slot.ResolvedSortingOrder,
                hidden = slot.EditHidden
            });
        }
        var cat = CatResolvedPlacement;
        result.Add(new RoomPlacementEditItem
        {
            key = CatPlacementKey,
            assetId = "cat_sleep",
            visualRect = cat.visualRect,
            position = cat.slotAnchor,
            scale = cat.scale,
            sortingOrder = cat.sortingOrder,
            hidden = catEditHidden
        });
        foreach (var pair in decorations)
            result.Add(pair.Value.ToEditItem());
        result.Add(ResolveReleaseShelfDisplay());
        result.Add(ResolveSfxShelfDisplay());
        result.Add(ResolveVoiceChangerPlacement());
        result.Sort((left, right) =>
            left.sortingOrder.CompareTo(right.sortingOrder));
        return result.ToArray();
    }

    public bool TryGetPlacementEditItem(string key,
        out RoomPlacementEditItem item)
    {
        var items = GetPlacementEditItems();
        for (var i = 0; i < items.Length; i++)
            if (string.Equals(items[i].key, key,
                    StringComparison.Ordinal))
            {
                item = items[i];
                return true;
            }
        item = default(RoomPlacementEditItem);
        return false;
    }

    public bool IsPlacementLocked(string key)
    {
        if (IsPlayerMovablePlacement(key))
            return false;
        RoomPlacementEditItem item;
        return PlacementsLocked && TryGetPlacementEditItem(key, out item);
    }

    private static bool IsPlayerMovablePlacement(string key)
    {
        return string.Equals(key, CatPlacementKey,
                   StringComparison.Ordinal) ||
               string.Equals(key, MidiPlacementKey,
                   StringComparison.Ordinal) ||
               string.Equals(key, ChairPlacementKey,
                   StringComparison.Ordinal) ||
               string.Equals(key, ReleaseShelfDisplayPlacementKey,
                   StringComparison.Ordinal) ||
               string.Equals(key, SfxShelfDisplayPlacementKey,
                   StringComparison.Ordinal) ||
               string.Equals(key, VoiceChangerPlacementKey,
                   StringComparison.Ordinal);
    }

    public bool ApplyPlacementEdit(string key, Vector2 position,
        float scale, int sortingOrder, bool hidden)
    {
        if (IsPlacementLocked(key)) return false;
        return ApplyPlacementEditUnchecked(key, position, scale,
            sortingOrder, hidden);
    }

    private bool ApplyPlacementEditUnchecked(string key, Vector2 position,
        float scale, int sortingOrder, bool hidden)
    {
        if (string.Equals(key, VoiceChangerPlacementKey,
                StringComparison.Ordinal))
        {
            hasVoiceChangerPlacementOverride = true;
            voiceChangerRuntimePosition = position;
            voiceChangerRuntimeScale = Mathf.Max(.05f, scale);
            voiceChangerRuntimeSortingOrder = sortingOrder;
            voiceChangerEditHidden = hidden;
            return true;
        }
        if (string.Equals(key, ReleaseShelfDisplayPlacementKey,
                StringComparison.Ordinal))
        {
            hasReleaseShelfDisplayOverride = true;
            releaseShelfDisplayRuntimePosition = position;
            releaseShelfDisplayRuntimeScale = Mathf.Max(.05f, scale);
            releaseShelfDisplayRuntimeSortingOrder = sortingOrder;
            releaseShelfDisplayHidden = hidden;
            return true;
        }
        if (string.Equals(key, SfxShelfDisplayPlacementKey,
                StringComparison.Ordinal))
        {
            hasSfxShelfDisplayOverride = true;
            sfxShelfDisplayRuntimePosition = position;
            sfxShelfDisplayRuntimeScale = Mathf.Max(.05f, scale);
            sfxShelfDisplayRuntimeSortingOrder = sortingOrder;
            sfxShelfDisplayHidden = hidden;
            return true;
        }
        if (string.Equals(key, CatPlacementKey, StringComparison.Ordinal))
        {
            hasCatPlacementOverride = true;
            catRuntimeAnchor = position;
            catRuntimeScale = Mathf.Max(.05f, scale);
            catRuntimeSortingOrder = sortingOrder;
            catEditHidden = hidden;
            return true;
        }
        RoomDecorationPlacement decoration;
        if (decorations.TryGetValue(key ?? "", out decoration))
        {
            decoration.Apply(position, scale, sortingOrder, hidden);
            return true;
        }
        RoomEquipmentSlot slot;
        if (!slots.TryGetValue(key ?? "", out slot) ||
            slot.CurrentDefinition == null)
            return false;
        slot.ApplyRuntimePlacement(position, scale, sortingOrder, hidden);
        return true;
    }

    public bool ResetPlacementEdit(string key)
    {
        if (IsPlacementLocked(key)) return false;
        return ResetPlacementEditUnchecked(key);
    }

    private bool ResetPlacementEditUnchecked(string key)
    {
        if (string.Equals(key, VoiceChangerPlacementKey,
                StringComparison.Ordinal))
        {
            hasVoiceChangerPlacementOverride = false;
            voiceChangerRuntimePosition = Vector2.zero;
            voiceChangerRuntimeScale = 1f;
            voiceChangerRuntimeSortingOrder = 35;
            voiceChangerEditHidden = false;
            return true;
        }
        if (string.Equals(key, ReleaseShelfDisplayPlacementKey,
                StringComparison.Ordinal))
        {
            hasReleaseShelfDisplayOverride = false;
            releaseShelfDisplayRuntimePosition = Vector2.zero;
            releaseShelfDisplayRuntimeScale = 1f;
            releaseShelfDisplayRuntimeSortingOrder = 100;
            releaseShelfDisplayHidden = false;
            return true;
        }
        if (string.Equals(key, SfxShelfDisplayPlacementKey,
                StringComparison.Ordinal))
        {
            hasSfxShelfDisplayOverride = false;
            sfxShelfDisplayRuntimePosition = Vector2.zero;
            sfxShelfDisplayRuntimeScale = 1f;
            sfxShelfDisplayRuntimeSortingOrder = 99;
            sfxShelfDisplayHidden = false;
            return true;
        }
        if (string.Equals(key, CatPlacementKey, StringComparison.Ordinal))
        {
            hasCatPlacementOverride = false;
            catRuntimeAnchor = Vector2.zero;
            catRuntimeScale = 1f;
            catRuntimeSortingOrder = 0;
            catEditHidden = false;
            return true;
        }
        RoomDecorationPlacement decoration;
        if (decorations.TryGetValue(key ?? "", out decoration))
        {
            decoration.Reset();
            return true;
        }
        RoomEquipmentSlot slot;
        if (!slots.TryGetValue(key ?? "", out slot)) return false;
        slot.ResetRuntimePlacement();
        return true;
    }

    public void SetAllPlacementEditItemsVisible()
    {
        foreach (var pair in slots)
            pair.Value.SetEditHidden(false);
        foreach (var pair in decorations)
            pair.Value.SetVisible();
        catEditHidden = false;
        releaseShelfDisplayHidden = false;
        sfxShelfDisplayHidden = false;
        voiceChangerEditHidden = false;
    }

    public RoomPlacementEditState CapturePlacementEditState(
        bool includeTemporaryHidden = true)
    {
        var items = GetPlacementEditItems();
        var entries = new RoomPlacementEditEntry[items.Length];
        for (var i = 0; i < items.Length; i++)
            entries[i] = new RoomPlacementEditEntry
            {
                key = items[i].key,
                assetId = items[i].assetId,
                position = items[i].position,
                scale = items[i].scale,
                sortingOrder = items[i].sortingOrder,
                hidden = includeTemporaryHidden && items[i].hidden
            };
        return new RoomPlacementEditState { items = entries };
    }

    public void ApplyPlacementEditState(RoomPlacementEditState editState)
    {
        ApplyPlacementEditStateUnchecked(editState);
    }

    private void ApplyPlacementEditStateUnchecked(
        RoomPlacementEditState editState)
    {
        if (editState == null || editState.items == null) return;
        for (var i = 0; i < editState.items.Length; i++)
        {
            var entry = editState.items[i];
            RoomPlacementEditItem current;
            if (entry == null ||
                !TryGetPlacementEditItem(entry.key, out current) ||
                IsPlacementLocked(entry.key) ||
                !string.Equals(entry.assetId, current.assetId,
                    StringComparison.Ordinal))
                continue;
            ApplyPlacementEditUnchecked(entry.key, entry.position,
                entry.scale, entry.sortingOrder, entry.hidden);
        }
    }

    public void SavePlacementEdits()
    {
        var json = JsonUtility.ToJson(CapturePlacementEditState(false));
        PlayerPrefs.SetString(PlacementSaveKey, json);
        PlayerPrefs.Save();
    }

    private void LoadPlacementEdits()
    {
        var json = PlayerPrefs.GetString(PlacementSaveKey, "");
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            ApplyPlacementEditStateUnchecked(
                JsonUtility.FromJson<RoomPlacementEditState>(json));
        }
        catch (ArgumentException exception)
        {
            Debug.LogWarning("Room placement save ignored: " +
                             exception.Message);
        }
    }

    public bool EquipToSlot(RoomEquipmentSlotType slotType,
        string equipmentId)
    {
        foreach (var pair in slots)
        {
            if (pair.Value.SlotType == slotType)
                return EquipToSlot(pair.Key, equipmentId);
        }
        return false;
    }

    public bool EquipToSlot(string slotName, string equipmentId)
    {
        RoomEquipmentSlot slot;
        EquipmentDefinition definition;
        if (!slots.TryGetValue(slotName, out slot) ||
            !definitions.TryGetValue(equipmentId ?? "", out definition) ||
            definition.slotType != slot.SlotType ||
            !OwnsEquipment(equipmentId))
            return false;

        if (!slot.ApplyDefinition(definition)) return false;
        WriteSlotToState(slotName, equipmentId);
        return true;
    }

    public bool AddOwnedEquipment(string equipmentId)
    {
        if (string.IsNullOrEmpty(equipmentId) ||
            !definitions.ContainsKey(equipmentId) || OwnsEquipment(equipmentId))
            return false;
        var owned = new List<string>(state.ownedEquipmentIds ??
                                     Array.Empty<string>()) { equipmentId };
        state.ownedEquipmentIds = owned.ToArray();
        return true;
    }

    public RoomState CaptureState() => state.Clone();

    /// <summary>
    /// Keeps the exact publication order for the physical release shelf.
    /// The newest song is stored first; republishing the same ID cannot create
    /// a duplicate case.
    /// </summary>
    public void RecordReleasedSong(string songId)
    {
        if (string.IsNullOrEmpty(songId)) return;
        var ordered = new List<string>();
        ordered.Add(songId);
        var existing = state.releasedSongIds ?? Array.Empty<string>();
        for (var index = 0; index < existing.Length; index++)
            if (!string.IsNullOrEmpty(existing[index]) &&
                !string.Equals(existing[index], songId,
                    StringComparison.Ordinal) &&
                !ordered.Contains(existing[index]))
                ordered.Add(existing[index]);
        state.releasedSongIds = ordered.ToArray();
    }

    public void ApplyState(RoomState incoming)
    {
        state = incoming == null ? new RoomState() : incoming.Clone();
        EnsureOwnedDefaults();
        ApplySavedSlot("MicrophoneSlot", state.microphoneId);
        ApplySavedSlot("ComputerSlot", state.computerId);
        ApplySavedSlot("MidiSlot", state.midiId);
        ApplySavedSlot("SpeakerLeftSlot", state.speakerLeftId);
        ApplySavedSlot("SpeakerRightSlot", state.speakerRightId);
    }

    private bool OwnsEquipment(string equipmentId)
    {
        if (state.ownedEquipmentIds == null) return false;
        for (var i = 0; i < state.ownedEquipmentIds.Length; i++)
            if (string.Equals(state.ownedEquipmentIds[i], equipmentId,
                    StringComparison.Ordinal))
                return true;
        return false;
    }

    private void ApplySavedSlot(string slotName, string equipmentId)
    {
        var slot = GetSlot(slotName);
        if (slot == null) return;
        if (string.IsNullOrEmpty(equipmentId) ||
            !EquipToSlot(slotName, equipmentId))
            slot.ClearEquipment();
    }

    private void WriteSlotToState(string slotName, string equipmentId)
    {
        switch (slotName)
        {
            case "MicrophoneSlot": state.microphoneId = equipmentId; break;
            case "ComputerSlot": state.computerId = equipmentId; break;
            case "MidiSlot": state.midiId = equipmentId; break;
            case "SpeakerLeftSlot": state.speakerLeftId = equipmentId; break;
            case "SpeakerRightSlot": state.speakerRightId = equipmentId; break;
        }
    }

    private void EnsureOwnedDefaults()
    {
        if (state.ownedEquipmentIds == null)
            state.ownedEquipmentIds = Array.Empty<string>();
        var defaults = new[]
        {
            state.microphoneId, state.computerId, state.midiId,
            state.speakerLeftId, state.speakerRightId
        };
        var owned = new List<string>(state.ownedEquipmentIds);
        for (var i = 0; i < defaults.Length; i++)
            if (!string.IsNullOrEmpty(defaults[i]) &&
                !owned.Contains(defaults[i]) && definitions.ContainsKey(defaults[i]))
                owned.Add(defaults[i]);
        state.ownedEquipmentIds = owned.ToArray();
    }

    private void LoadVisualResources()
    {
        StaticBackground = Resources.Load<Texture2D>(
            "Room/Background/room_background_layer_v2");
        CatIdleFrames = new[]
        {
            Resources.Load<Texture2D>("Room/Animated/cat_idle_01"),
            Resources.Load<Texture2D>("Room/Animated/cat_idle_02"),
            Resources.Load<Texture2D>("Room/Animated/cat_idle_03"),
            Resources.Load<Texture2D>("Room/Animated/cat_idle_04")
        };
        CatShadowTexture = Resources.Load<Texture2D>(
            "Room/Animated/cat_shadow_01");
        LampTexture = Resources.Load<Texture2D>(
            "Room/Decoration/lamp_hanging_01");
    }

    private void LoadDecorations()
    {
        decorations.Clear();

        // Final authored composition captured from the in-game placement
        // editor. These values are intentionally fixed and portable.
        AddDecoration("DecorPosterRapOrDie", "poster-01-rap-or-die",
            new Vector2(331f, 349f), .50f, -50);
        AddDecoration("DecorPosterBadIdeas", "poster-04-bad-ideas-good-music",
            new Vector2(458f, 292f), .50f, -49);
        AddDecoration("DecorPosterUnderground", "poster-06-underground",
            new Vector2(1209f, 284f), .50f, -48);

        AddDecoration("DecorNoteDontQuit", "note-01-dont-quit",
            new Vector2(529f, 416f), .52f, -47);
        AddDecoration("DecorNoteIdeas", "note-04-ideas-checklist",
            new Vector2(586f, 428f), .52f, -46);
        AddDecoration("DecorNoteSameDay", "note-06-same-shit-different-day",
            new Vector2(615f, 407f), .52f, -45);

        AddDecoration("DecorStickerSmiley", "sticker-01-dripping-smiley",
            new Vector2(602f, 296f), .65f, -44);
        AddDecoration("DecorStickerRap", "sticker-02-rap",
            new Vector2(964f, 420f), .65f, -43);
        AddDecoration("DecorStickerHeart", "sticker-07-dripping-heart",
            new Vector2(1274f, 440f), .65f, -42);

        AddDecoration(ChairPlacementKey, "chair-office-draped",
            new Vector2(792f, 778f), .66f, 60);
    }

    private void AddDecoration(string key, string assetId,
        Vector2 position, float scale, int sortingOrder)
    {
        var texture = Resources.Load<Texture2D>(
            "Room/Decoration/UserDecor/" + assetId);
        if (texture == null) return;
        decorations[key] = new RoomDecorationPlacement(key, assetId,
            texture, position, scale, sortingOrder);
    }

    private void LoadDefinitions()
    {
        definitions.Clear();
        var authored = Resources.LoadAll<EquipmentDefinition>(
            "Room/Definitions");
        for (var i = 0; i < authored.Length; i++)
            if (authored[i] != null && !string.IsNullOrEmpty(authored[i].id))
            {
                if (!authored[i].roomPlacement.IsConfigured)
                    authored[i].roomPlacement = DefaultAssetPlacement(
                        authored[i].id);
                definitions[authored[i].id] = authored[i];
            }

        AddRuntimeDefinition("mic_condenser_01", "二手电容麦",
            "Microphone", RoomEquipmentSlotType.Microphone,
            "Room/Equipment/mic_condenser_01", 1);
        AddRuntimeDefinition("computer_old_01", "旧电脑", "Computer",
            RoomEquipmentSlotType.Computer,
            "Room/Equipment/computer_old_body_01", 1);
        AddRuntimeDefinition("midi_small_01", "小型 MIDI 键盘", "Midi",
            RoomEquipmentSlotType.Midi,
            "Room/Equipment/midi_small_01", 1);
        AddRuntimeDefinition("speaker_monitor_01", "旧监听音箱",
            "Speaker", RoomEquipmentSlotType.Speaker,
            "Room/Equipment/speaker_monitor_01", 1);
        AddRuntimeDefinition("studio_collection_shelf_01", "三层收藏架",
            "Collection Shelf", RoomEquipmentSlotType.Shelf,
            "Room/Furniture/studio_collection_shelf_01", 1);
    }

    private void AddRuntimeDefinition(string id, string displayName,
        string category, RoomEquipmentSlotType slotType, string resourcePath,
        int visualLevel)
    {
        if (definitions.ContainsKey(id)) return;
        var definition = ScriptableObject.CreateInstance<EquipmentDefinition>();
        definition.name = id;
        definition.id = id;
        definition.displayName = displayName;
        definition.category = category;
        definition.slotType = slotType;
        definition.visualLevel = visualLevel;
        definition.roomPlacement = DefaultAssetPlacement(id);
        definition.SetRuntimeTexture(Resources.Load<Texture2D>(resourcePath));
        definitions[id] = definition;
    }

    private void EnsureSlots()
    {
        EnsureSlot(floorSlotsRoot, "MicrophoneSlot", "MicrophoneStandSlot",
            RoomEquipmentSlotType.Microphone,
            RoomSlotPlacement.Create(new Vector2(408f, 988f), 1f,
                40, RoomPlacementSurface.Floor,
                default(Rect),
                new Vector2(330f, 530f), new Vector2(0f, -255f)));
        EnsureSlot(deskSlotsRoot, "ComputerSlot", "ComputerSlot",
            RoomEquipmentSlotType.Computer,
            RoomSlotPlacement.Create(new Vector2(663f, 603f), 1f,
                20, RoomPlacementSurface.Desk,
                default(Rect),
                new Vector2(260f, 190f), new Vector2(0f, -78f)));
        EnsureSlot(deskSlotsRoot, MidiPlacementKey, MidiPlacementKey,
            RoomEquipmentSlotType.Midi,
            RoomSlotPlacement.Create(new Vector2(997f, 597f), 1f,
                30, RoomPlacementSurface.Desk,
                default(Rect),
                new Vector2(210f, 84f), new Vector2(0f, -31f)));
        EnsureSlot(deskSlotsRoot, "SpeakerLeftSlot", "SpeakerLeftSlot",
            RoomEquipmentSlotType.Speaker,
            RoomSlotPlacement.Create(new Vector2(470f, 597f), 1f,
                10, RoomPlacementSurface.Desk,
                default(Rect),
                new Vector2(126f, 174f), new Vector2(0f, -77f)));
        EnsureSlot(deskSlotsRoot, "SpeakerRightSlot", "SpeakerRightSlot",
            RoomEquipmentSlotType.Speaker,
            RoomSlotPlacement.Create(new Vector2(855f, 601f), 1f,
                10, RoomPlacementSurface.Desk,
                default(Rect),
                new Vector2(126f, 174f), new Vector2(0f, -77f)));
        EnsureSlot(floorSlotsRoot, CollectionShelfPlacementKey,
            CollectionShelfPlacementKey, RoomEquipmentSlotType.Shelf,
            RoomSlotPlacement.Create(new Vector2(1700f, 954f), 1f,
                5, RoomPlacementSurface.Floor,
                new Rect(1060f, 300f, 503f, 580f),
                new Vector2(470f, 560f), new Vector2(0f, -275f)));

        RoomEquipmentSlot shelfSlot;
        EquipmentDefinition shelfDefinition;
        if (slots.TryGetValue(CollectionShelfPlacementKey, out shelfSlot) &&
            definitions.TryGetValue("studio_collection_shelf_01",
                out shelfDefinition))
            shelfSlot.ApplyDefinition(shelfDefinition);
    }

    private void EnsureSlot(Transform slotRoot, string slotName,
        string transformName, RoomEquipmentSlotType slotType,
        RoomSlotPlacement placement)
    {
        var slotTransform = EnsureChild(slotRoot, transformName);
        var slot = slotTransform.GetComponent<RoomEquipmentSlot>();
        if (slot == null)
            slot = slotTransform.gameObject.AddComponent<RoomEquipmentSlot>();
        slot.Configure(slotType, placement);
        slots[slotName] = slot;
        EnsureChild(interactionRoot, slotName.Replace("Slot", "Hotspot"));
    }

    private static RoomSlotPlacement CatSlotPlacement() =>
        RoomSlotPlacement.Create(new Vector2(1258f, 597f), 1f, 50,
            RoomPlacementSurface.Desk,
            default(Rect),
            new Vector2(174f, 106f), new Vector2(0f, -45f));

    private static RoomPlacementProfile CatAssetPlacement() =>
        RoomPlacementProfile.Create(new Vector2(192f, 112f),
            new Vector2(96f, 101f), .8f, new Vector2(112f, 12f),
            new Vector2(0f, -3f), .6f);

    private ResolvedRoomPlacement ResolveCatPlacement()
    {
        var slot = CatSlotPlacement();
        var profile = CatAssetPlacement();
        if (hasCatPlacementOverride)
        {
            slot.anchorPoint = catRuntimeAnchor - profile.localOffsetPixels;
            slot.defaultScale = catRuntimeScale /
                Mathf.Max(.01f, profile.displayScale);
            slot.sortingOrder = catRuntimeSortingOrder -
                profile.sortingOffset;
        }
        return RoomPlacementResolver.Resolve(slot, profile);
    }

    private RoomPlacementEditItem ResolveReleaseShelfDisplay()
    {
        // Source-pixel coordinates match the room artwork. The default puts
        // the cases low in the first rack bay, with their labels just above
        // the first wooden shelf. It remains freely adjustable in F8 mode.
        var position = hasReleaseShelfDisplayOverride
            ? releaseShelfDisplayRuntimePosition
            : new Vector2(1309f, 300f);
        var scale = hasReleaseShelfDisplayOverride
            ? releaseShelfDisplayRuntimeScale : 1f;
        var sortingOrder = hasReleaseShelfDisplayOverride
            ? releaseShelfDisplayRuntimeSortingOrder : 100;
        var size = new Vector2(478f, 180f) * scale;
        return new RoomPlacementEditItem
        {
            key = ReleaseShelfDisplayPlacementKey,
            assetId = "release_shelf_display",
            visualRect = new Rect(position - size * .5f, size),
            position = position,
            scale = scale,
            sortingOrder = sortingOrder,
            hidden = releaseShelfDisplayHidden
        };
    }

    private RoomPlacementEditItem ResolveSfxShelfDisplay()
    {
        // Until the player moves it, mirror the released-record display's
        // current scale and width. This keeps both collection rows aligned
        // even when an older placement save resized the release row.
        var release = ResolveReleaseShelfDisplay();
        var scale = hasSfxShelfDisplayOverride
            ? sfxShelfDisplayRuntimeScale : release.scale;
        var size = new Vector2(478f, 180f) * scale;
        var position = hasSfxShelfDisplayOverride
            ? sfxShelfDisplayRuntimePosition
            : new Vector2(release.position.x,
                release.visualRect.yMax + 32f + size.y * .5f);
        return new RoomPlacementEditItem
        {
            key = SfxShelfDisplayPlacementKey,
            assetId = "sfx_shelf_display",
            visualRect = new Rect(position - size * .5f, size),
            position = position,
            scale = scale,
            sortingOrder = hasSfxShelfDisplayOverride
                ? sfxShelfDisplayRuntimeSortingOrder : 99,
            hidden = sfxShelfDisplayHidden
        };
    }

    private RoomPlacementEditItem ResolveVoiceChangerPlacement()
    {
        // The device is unlocked by gameplay, but its authored room position
        // lives with the other placement-edit data so F8 can move and persist
        // it without coupling the room controller to progression state.
        var position = hasVoiceChangerPlacementOverride
            ? voiceChangerRuntimePosition : new Vector2(1186f, 575f);
        var scale = hasVoiceChangerPlacementOverride
            ? voiceChangerRuntimeScale : 1f;
        var sortingOrder = hasVoiceChangerPlacementOverride
            ? voiceChangerRuntimeSortingOrder : 35;
        var size = new Vector2(112f, 82f) * scale;
        return new RoomPlacementEditItem
        {
            key = VoiceChangerPlacementKey,
            assetId = "voice_changer_mixer_01",
            visualRect = new Rect(position - size * .5f, size),
            position = position,
            scale = scale,
            sortingOrder = sortingOrder,
            hidden = voiceChangerEditHidden
        };
    }

    private static RoomPlacementProfile DefaultAssetPlacement(string id)
    {
        switch (id)
        {
            case "mic_condenser_01":
                return RoomPlacementProfile.Create(new Vector2(184f, 300f),
                    new Vector2(92f, 290f), 1.75f,
                    new Vector2(112f, 6f), new Vector2(0f, -3f), .5f);
            case "computer_old_01":
                return RoomPlacementProfile.Create(new Vector2(230f, 167f),
                    new Vector2(115f, 161f), 1f,
                    new Vector2(190f, 10f), new Vector2(0f, -3f), .5f);
            case "midi_small_01":
                return RoomPlacementProfile.Create(new Vector2(220f, 65f),
                    new Vector2(110f, 62f), .84f,
                    new Vector2(180f, 9f), new Vector2(0f, -2f), .5f);
            case "speaker_monitor_01":
                return RoomPlacementProfile.Create(new Vector2(110f, 161f),
                    new Vector2(55f, 158f), .96f,
                    new Vector2(78f, 8f), new Vector2(0f, -2f), .45f);
            case "studio_collection_shelf_01":
                return RoomPlacementProfile.Create(new Vector2(500f, 546f),
                    new Vector2(250f, 538f), 1f,
                    new Vector2(430f, 10f), new Vector2(0f, -4f), .28f);
            default:
                return RoomPlacementProfile.Create(new Vector2(100f, 100f),
                    new Vector2(50f, 100f), 1f,
                    new Vector2(70f, 8f), new Vector2(0f, -2f), .18f,
                    0, true);
        }
    }

    private void EnsureHierarchy()
    {
        roomRoot = EnsureChild(transform, "Room");
        EnsureChild(roomRoot, "BackgroundLayer");
        EnsureChild(roomRoot, "FurnitureLayer");
        EnsureChild(roomRoot, "EquipmentLayer");
        floorSlotsRoot = EnsureChild(roomRoot, "FloorSlots");
        deskSlotsRoot = EnsureChild(roomRoot, "DeskSlots");
        var decorationLayer = EnsureChild(roomRoot, "DecorationLayer");
        var lamp = EnsureChild(decorationLayer, "LampRoot");
        EnsureChild(lamp, "LampSprite");
        var animalLayer = EnsureChild(roomRoot, "AnimalLayer");
        var cat = EnsureChild(animalLayer, "CatRoot");
        EnsureChild(cat, "Shadow");
        EnsureChild(cat, "CatSprite");
        var animationLayer = EnsureChild(roomRoot, "AnimationLayer");
        var monitor = EnsureChild(animationLayer, "MonitorAnimation");
        EnsureChild(monitor, "ScreenOverlay");
        var lampAnimation = EnsureChild(animationLayer, "LampAnimation");
        EnsureChild(lampAnimation, "GlowOverlay");
        EnsureChild(animationLayer, "DustParticle");
        interactionRoot = EnsureChild(roomRoot, "InteractionLayer");
        EnsureChild(interactionRoot, "CatHotspot");
        EnsureChild(roomRoot, "UILayer");
    }

    private static Transform EnsureChild(Transform parent, string childName)
    {
        var child = parent.Find(childName);
        if (child != null) return child;
        var childObject = new GameObject(childName);
        childObject.transform.SetParent(parent, false);
        return childObject.transform;
    }

    private sealed class RoomDecorationPlacement
    {
        public readonly Texture2D texture;

        private readonly string key;
        private readonly string assetId;
        private readonly Vector2 defaultPosition;
        private readonly float defaultScale;
        private readonly int defaultSortingOrder;
        private bool hasOverride;
        private Vector2 runtimePosition;
        private float runtimeScale;
        private int runtimeSortingOrder;
        private bool hidden;

        public RoomDecorationPlacement(string key, string assetId,
            Texture2D texture, Vector2 position, float scale,
            int sortingOrder)
        {
            this.key = key;
            this.assetId = assetId;
            this.texture = texture;
            defaultPosition = position;
            defaultScale = scale;
            defaultSortingOrder = sortingOrder;
        }

        public RoomPlacementEditItem ToEditItem()
        {
            var position = hasOverride ? runtimePosition : defaultPosition;
            var scale = hasOverride ? runtimeScale : defaultScale;
            var order = hasOverride ? runtimeSortingOrder :
                defaultSortingOrder;
            var size = new Vector2(texture.width * scale,
                texture.height * scale);
            return new RoomPlacementEditItem
            {
                key = key,
                assetId = assetId,
                visualRect = new Rect(position - size * .5f, size),
                position = position,
                scale = scale,
                sortingOrder = order,
                hidden = hidden
            };
        }

        public void Apply(Vector2 position, float scale, int sortingOrder,
            bool hidden)
        {
            hasOverride = true;
            runtimePosition = position;
            runtimeScale = Mathf.Max(.05f, scale);
            runtimeSortingOrder = sortingOrder;
            this.hidden = hidden;
        }

        public void Reset()
        {
            hasOverride = false;
            runtimePosition = Vector2.zero;
            runtimeScale = 1f;
            runtimeSortingOrder = 0;
            hidden = false;
        }

        public void SetVisible()
        {
            hidden = false;
        }
    }
}
