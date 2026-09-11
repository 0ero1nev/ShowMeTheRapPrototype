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
    private const string InternetPlacementSaveKey =
        "ShowMeTheRap.RoomPlacementEdit.Internet.v1";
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
    public const string SfxSamplerDevicePlacementKey =
        "SfxSamplerDevice";
    public const string InternetCouchPlacementKey =
        "InternetDecorCouch";
    public const string InternetEquipmentRackPlacementKey =
        "InternetDecorEquipmentRack";
    public const string InternetRugPlacementKey =
        "InternetDecorRug";
    public const string InternetRoadCasesPlacementKey =
        "InternetDecorRoadCases";
    public const string InternetMicrophonePlacementKey =
        "InternetMicrophone";
    public const string InternetComputerPlacementKey =
        "InternetComputer";
    public const string InternetComputerScreenOverlayPlacementKey =
        "InternetComputerScreenWaveformOverlay";
    public const string InternetMidiPlacementKey =
        "InternetMidi";
    public const string InternetSpeakerLeftPlacementKey =
        "InternetSpeakerLeft";
    public const string InternetSpeakerRightPlacementKey =
        "InternetSpeakerRight";
    public const string InternetChairPlacementKey =
        "InternetChair";
    public const string InternetCatPlacementKey =
        "InternetCat";
    public const string InternetCollectionShelfPlacementKey =
        "InternetCollectionShelf";
    public const string InternetSfxShelfDisplayPlacementKey =
        "InternetSfxShelfDisplay";
    public const string InternetReleaseShelfPlacementKey =
        "InternetReleaseShelfDisplay";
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
    private readonly Dictionary<string, RoomDecorationPlacement>
        internetDecorations = new Dictionary<string, RoomDecorationPlacement>(
            StringComparer.Ordinal);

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
    private bool hasSfxSamplerDeviceOverride;
    private Vector2 sfxSamplerDeviceRuntimePosition;
    private float sfxSamplerDeviceRuntimeScale = 1f;
    private int sfxSamplerDeviceRuntimeSortingOrder = 34;
    private bool sfxSamplerDeviceEditHidden;
    private bool hasInternetSfxSamplerDeviceOverride;
    private Vector2 internetSfxSamplerDeviceRuntimePosition;
    private float internetSfxSamplerDeviceRuntimeScale = 1f;
    private int internetSfxSamplerDeviceRuntimeSortingOrder = 34;
    private bool internetSfxSamplerDeviceEditHidden;
    private bool hasInternetReleaseShelfOverride;
    private Vector2 internetReleaseShelfRuntimePosition;
    private Vector2 internetReleaseShelfRuntimeSize;
    private int internetReleaseShelfRuntimeSortingOrder = -10;
    private bool internetReleaseShelfHidden;
    private bool hasInternetSfxShelfDisplayOverride;
    private Vector2 internetSfxShelfDisplayRuntimePosition;
    private float internetSfxShelfDisplayRuntimeScale = 1f;
    private int internetSfxShelfDisplayRuntimeSortingOrder = 99;
    private bool internetSfxShelfDisplayHidden;
    private bool hasInternetComputerScreenOverlayOverride;
    private Vector2 internetComputerScreenOverlayRuntimePosition;
    private Vector2 internetComputerScreenOverlayRuntimeSize;
    private int internetComputerScreenOverlayRuntimeSortingOrder = 21;
    private bool internetComputerScreenOverlayHidden;

    public Texture2D StaticBackground { get; private set; }
    public Texture2D InternetStaticBackground { get; private set; }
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
                                    internetDecorations.Count > 0 &&
                                    StaticBackground != null &&
                                    InternetStaticBackground != null;
    public bool PlacementsLocked => true;
    public bool UseInternetPlacementLayout { get; set; }
    public bool HasEditablePlacements => !UseInternetPlacementLayout ||
                                         internetDecorations.Count > 0;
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
        LoadInternetDecorations();
        LoadDefinitions();
        EnsureSlots();
        ApplyState(state);
        if (Application.isPlaying)
        {
            LoadPlacementEdits();
            LoadInternetPlacementEdits();
        }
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
        var source = UseInternetPlacementLayout
            ? internetDecorations : decorations;
        return source.TryGetValue(key ?? "", out decoration)
            ? decoration.texture : null;
    }

    public RoomPlacementEditItem[] GetPlacementEditItems()
    {
        if (UseInternetPlacementLayout)
        {
            var internetItems = new List<RoomPlacementEditItem>();
            foreach (var pair in internetDecorations)
                internetItems.Add(pair.Value.ToEditItem());
            internetItems.Add(ResolveInternetReleaseShelfDisplay());
            internetItems.Add(ResolveInternetSfxShelfDisplay());
            internetItems.Add(ResolveSfxSamplerDevicePlacement(true));
            internetItems.Add(ResolveInternetComputerScreenOverlay());
            internetItems.Sort((left, right) =>
                left.sortingOrder.CompareTo(right.sortingOrder));
            return internetItems.ToArray();
        }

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
        result.Add(ResolveSfxSamplerDevicePlacement(false));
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
        if (UseInternetPlacementLayout)
        {
            RoomPlacementEditItem internetItem;
            return !TryGetPlacementEditItem(key, out internetItem);
        }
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
                   StringComparison.Ordinal) ||
               string.Equals(key, SfxSamplerDevicePlacementKey,
                   StringComparison.Ordinal);
    }

    public bool ApplyPlacementEdit(string key, Vector2 position,
        float scale, int sortingOrder, bool hidden)
    {
        if (IsPlacementLocked(key)) return false;
        return ApplyPlacementEditUnchecked(key, position, scale,
            sortingOrder, hidden);
    }

    public bool ApplyPlacementEditWithSize(string key, Vector2 position,
        float scale, Vector2 size, int sortingOrder, bool hidden)
    {
        if (IsPlacementLocked(key)) return false;
        if (!ApplyPlacementEditUnchecked(key, position, scale,
                sortingOrder, hidden))
            return false;
        if (!UseInternetPlacementLayout)
            return true;
        if (string.Equals(key, InternetReleaseShelfPlacementKey,
                StringComparison.Ordinal))
        {
            hasInternetReleaseShelfOverride = true;
            internetReleaseShelfRuntimeSize = new Vector2(
                Mathf.Max(300f, size.x), Mathf.Max(110f, size.y));
        }
        else if (string.Equals(key,
                     InternetComputerScreenOverlayPlacementKey,
                     StringComparison.Ordinal))
        {
            hasInternetComputerScreenOverlayOverride = true;
            internetComputerScreenOverlayRuntimeSize = new Vector2(
                Mathf.Max(80f, size.x), Mathf.Max(30f, size.y));
        }
        return true;
    }

    private bool ApplyPlacementEditUnchecked(string key, Vector2 position,
        float scale, int sortingOrder, bool hidden)
    {
        if (UseInternetPlacementLayout)
        {
            if (string.Equals(key,
                    InternetComputerScreenOverlayPlacementKey,
                    StringComparison.Ordinal))
            {
                var current = ResolveInternetComputerScreenOverlay();
                hasInternetComputerScreenOverlayOverride = true;
                internetComputerScreenOverlayRuntimePosition = position;
                internetComputerScreenOverlayRuntimeSize =
                    current.visualRect.size;
                internetComputerScreenOverlayRuntimeSortingOrder =
                    sortingOrder;
                internetComputerScreenOverlayHidden = hidden;
                return true;
            }
            if (string.Equals(key,
                    InternetSfxShelfDisplayPlacementKey,
                    StringComparison.Ordinal))
            {
                hasInternetSfxShelfDisplayOverride = true;
                internetSfxShelfDisplayRuntimePosition = position;
                internetSfxShelfDisplayRuntimeScale = Mathf.Max(.05f,
                    scale);
                internetSfxShelfDisplayRuntimeSortingOrder = sortingOrder;
                internetSfxShelfDisplayHidden = hidden;
                return true;
            }
            if (string.Equals(key, SfxSamplerDevicePlacementKey,
                    StringComparison.Ordinal))
            {
                hasInternetSfxSamplerDeviceOverride = true;
                internetSfxSamplerDeviceRuntimePosition = position;
                internetSfxSamplerDeviceRuntimeScale = Mathf.Max(.05f,
                    scale);
                internetSfxSamplerDeviceRuntimeSortingOrder = sortingOrder;
                internetSfxSamplerDeviceEditHidden = hidden;
                return true;
            }
            if (string.Equals(key, InternetReleaseShelfPlacementKey,
                    StringComparison.Ordinal))
            {
                var current = ResolveInternetReleaseShelfDisplay();
                hasInternetReleaseShelfOverride = true;
                internetReleaseShelfRuntimePosition = position;
                internetReleaseShelfRuntimeSize = current.visualRect.size;
                internetReleaseShelfRuntimeSortingOrder = sortingOrder;
                internetReleaseShelfHidden = hidden;
                return true;
            }
            RoomDecorationPlacement internetDecoration;
            if (!internetDecorations.TryGetValue(key ?? "",
                    out internetDecoration))
                return false;
            internetDecoration.Apply(position, scale, sortingOrder, hidden);
            return true;
        }
        if (string.Equals(key, SfxSamplerDevicePlacementKey,
                StringComparison.Ordinal))
        {
            hasSfxSamplerDeviceOverride = true;
            sfxSamplerDeviceRuntimePosition = position;
            sfxSamplerDeviceRuntimeScale = Mathf.Max(.05f, scale);
            sfxSamplerDeviceRuntimeSortingOrder = sortingOrder;
            sfxSamplerDeviceEditHidden = hidden;
            return true;
        }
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
        if (UseInternetPlacementLayout)
        {
            if (string.Equals(key,
                    InternetComputerScreenOverlayPlacementKey,
                    StringComparison.Ordinal))
            {
                hasInternetComputerScreenOverlayOverride = false;
                internetComputerScreenOverlayRuntimePosition = Vector2.zero;
                internetComputerScreenOverlayRuntimeSize = Vector2.zero;
                internetComputerScreenOverlayRuntimeSortingOrder = 21;
                internetComputerScreenOverlayHidden = false;
                return true;
            }
            if (string.Equals(key,
                    InternetSfxShelfDisplayPlacementKey,
                    StringComparison.Ordinal))
            {
                hasInternetSfxShelfDisplayOverride = false;
                internetSfxShelfDisplayRuntimePosition = Vector2.zero;
                internetSfxShelfDisplayRuntimeScale = 1f;
                internetSfxShelfDisplayRuntimeSortingOrder = 99;
                internetSfxShelfDisplayHidden = false;
                return true;
            }
            if (string.Equals(key, SfxSamplerDevicePlacementKey,
                    StringComparison.Ordinal))
            {
                hasInternetSfxSamplerDeviceOverride = false;
                internetSfxSamplerDeviceRuntimePosition = Vector2.zero;
                internetSfxSamplerDeviceRuntimeScale = 1f;
                internetSfxSamplerDeviceRuntimeSortingOrder = 34;
                internetSfxSamplerDeviceEditHidden = false;
                return true;
            }
            if (string.Equals(key, InternetReleaseShelfPlacementKey,
                    StringComparison.Ordinal))
            {
                hasInternetReleaseShelfOverride = false;
                internetReleaseShelfRuntimePosition = Vector2.zero;
                internetReleaseShelfRuntimeSize = Vector2.zero;
                internetReleaseShelfRuntimeSortingOrder = -10;
                internetReleaseShelfHidden = false;
                return true;
            }
            RoomDecorationPlacement internetDecoration;
            if (!internetDecorations.TryGetValue(key ?? "",
                    out internetDecoration))
                return false;
            internetDecoration.Reset();
            return true;
        }
        if (string.Equals(key, SfxSamplerDevicePlacementKey,
                StringComparison.Ordinal))
        {
            hasSfxSamplerDeviceOverride = false;
            sfxSamplerDeviceRuntimePosition = Vector2.zero;
            sfxSamplerDeviceRuntimeScale = 1f;
            sfxSamplerDeviceRuntimeSortingOrder = 34;
            sfxSamplerDeviceEditHidden = false;
            return true;
        }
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
        if (UseInternetPlacementLayout)
        {
            foreach (var pair in internetDecorations)
                pair.Value.SetVisible();
            internetReleaseShelfHidden = false;
            internetSfxShelfDisplayHidden = false;
            internetSfxSamplerDeviceEditHidden = false;
            internetComputerScreenOverlayHidden = false;
            return;
        }
        foreach (var pair in slots)
            pair.Value.SetEditHidden(false);
        foreach (var pair in decorations)
            pair.Value.SetVisible();
        catEditHidden = false;
        releaseShelfDisplayHidden = false;
        sfxShelfDisplayHidden = false;
        voiceChangerEditHidden = false;
        sfxSamplerDeviceEditHidden = false;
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
                size = items[i].supportsSizeEditing
                    ? items[i].visualRect.size : Vector2.zero,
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
                IsPlacementLocked(entry.key))
                continue;
            var assetMatches = string.Equals(entry.assetId,
                current.assetId, StringComparison.Ordinal);
            var upgradesOldInternetComputer =
                UseInternetPlacementLayout &&
                string.Equals(entry.key, InternetComputerPlacementKey,
                    StringComparison.Ordinal) &&
                string.Equals(entry.assetId, "computer_old_body_01",
                    StringComparison.Ordinal) &&
                string.Equals(current.assetId,
                    "computer_ultrawide_pro_01",
                    StringComparison.Ordinal);
            var upgradesFrontFacingInternetCouch =
                UseInternetPlacementLayout &&
                string.Equals(entry.key, InternetCouchPlacementKey,
                    StringComparison.Ordinal) &&
                string.Equals(entry.assetId, "studio_couch_worn_01",
                    StringComparison.Ordinal) &&
                string.Equals(current.assetId,
                    "studio_couch_worn_angled_02",
                    StringComparison.Ordinal);
            var upgradesOldInternetMicrophone =
                UseInternetPlacementLayout &&
                string.Equals(entry.key, InternetMicrophonePlacementKey,
                    StringComparison.Ordinal) &&
                string.Equals(entry.assetId, "mic_condenser_01",
                    StringComparison.Ordinal) &&
                string.Equals(current.assetId,
                    "mic_condenser_pro_02",
                    StringComparison.Ordinal);
            if (!assetMatches && !upgradesOldInternetComputer &&
                !upgradesFrontFacingInternetCouch &&
                !upgradesOldInternetMicrophone)
                continue;
            var migratedScale = upgradesOldInternetMicrophone
                ? entry.scale * (901f / 980f)
                : entry.scale;
            if (current.supportsSizeEditing && entry.size.x > 0f &&
                entry.size.y > 0f)
                ApplyPlacementEditWithSize(entry.key, entry.position,
                    migratedScale, entry.size, entry.sortingOrder,
                    entry.hidden);
            else
                ApplyPlacementEditUnchecked(entry.key, entry.position,
                    migratedScale, entry.sortingOrder, entry.hidden);
        }
    }

    public void SavePlacementEdits()
    {
        var json = JsonUtility.ToJson(CapturePlacementEditState(false));
        PlayerPrefs.SetString(UseInternetPlacementLayout
            ? InternetPlacementSaveKey : PlacementSaveKey, json);
        PlayerPrefs.Save();
    }

    private void LoadPlacementEdits()
    {
        var json = PlayerPrefs.GetString(UseInternetPlacementLayout
            ? InternetPlacementSaveKey : PlacementSaveKey, "");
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

    private void LoadInternetPlacementEdits()
    {
        var previousLayout = UseInternetPlacementLayout;
        UseInternetPlacementLayout = true;
        LoadPlacementEdits();
        UseInternetPlacementLayout = previousLayout;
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
        InternetStaticBackground = Resources.Load<Texture2D>(
            "Room/Background/room_background_internet_wide_v1");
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

    private void LoadInternetDecorations()
    {
        internetDecorations.Clear();

        // Chapter two is a separate, camera-pulled-back composition. Every
        // foreground object is intentionally independent from the chapter-one
        // placement save so the first room remains exactly as authored.
        AddInternetDecoration(InternetRugPlacementKey,
            "studio_rug_persian_01",
            "Room/Furniture/Chapter2/studio_rug_persian_01",
            new Vector2(790f, 835f), .47f, -20);
        AddInternetDecoration(InternetEquipmentRackPlacementKey,
            "studio_equipment_rack_tall_01",
            "Room/Furniture/Chapter2/studio_equipment_rack_tall_01",
            new Vector2(1325f, 620f), .28f, 5);
        AddInternetDecoration(InternetCollectionShelfPlacementKey,
            "studio_collection_shelf_01",
            "Room/Furniture/studio_collection_shelf_01",
            new Vector2(330f, 515f), .62f, 6);

        AddInternetDecoration(InternetComputerPlacementKey,
            "computer_ultrawide_pro_01",
            "Room/Equipment/computer_ultrawide_pro_01",
            new Vector2(735f, 500f), .16f, 20);
        AddInternetDecoration(InternetSpeakerLeftPlacementKey,
            "speaker_monitor_01", "Room/Equipment/speaker_monitor_01",
            new Vector2(590f, 520f), .128f, 18);
        AddInternetDecoration(InternetSpeakerRightPlacementKey,
            "speaker_monitor_01", "Room/Equipment/speaker_monitor_01",
            new Vector2(875f, 520f), .128f, 18);
        AddInternetDecoration(InternetMidiPlacementKey,
            "midi_small_01", "Room/Equipment/midi_small_01",
            new Vector2(925f, 575f), .12f, 30);
        AddInternetDecoration(InternetMicrophonePlacementKey,
            "mic_condenser_pro_02", "Room/Equipment/mic_condenser_pro_02",
            new Vector2(425f, 690f), .276f, 40);

        AddInternetDecoration(InternetCouchPlacementKey,
            "studio_couch_worn_angled_02",
            "Room/Furniture/Chapter2/studio_couch_worn_angled_02",
            new Vector2(230f, 760f), .22f, 45);
        AddInternetDecoration(InternetRoadCasesPlacementKey,
            "studio_road_cases_cluster_01",
            "Room/Furniture/Chapter2/studio_road_cases_cluster_01",
            new Vector2(1420f, 860f), .17f, 50);
        AddInternetDecoration(InternetChairPlacementKey,
            "chair-office-draped", "Room/Decoration/UserDecor/chair-office-draped",
            new Vector2(790f, 760f), .25f, 60);
        AddInternetDecoration(InternetCatPlacementKey,
            "cat_sleep", "Room/Animated/cat_idle_01",
            new Vector2(1090f, 845f), .55f, 70);
    }

    private void AddInternetDecoration(string key, string assetId,
        string resourcePath, Vector2 position, float scale, int sortingOrder)
    {
        var texture = Resources.Load<Texture2D>(resourcePath);
        if (texture == null) return;
        internetDecorations[key] = new RoomDecorationPlacement(key, assetId,
            texture, position, scale, sortingOrder);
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
        // Match the final F8-authored placement so a fresh install uses the
        // same shelf layout as the development machine.
        var position = hasReleaseShelfDisplayOverride
            ? releaseShelfDisplayRuntimePosition
            : new Vector2(1693f, 401f);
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

    private RoomPlacementEditItem ResolveInternetReleaseShelfDisplay()
    {
        var position = hasInternetReleaseShelfOverride
            ? internetReleaseShelfRuntimePosition
            : new Vector2(930f, 250f);
        var size = hasInternetReleaseShelfOverride &&
                   internetReleaseShelfRuntimeSize.x > 0f &&
                   internetReleaseShelfRuntimeSize.y > 0f
            ? internetReleaseShelfRuntimeSize
            : new Vector2(620f, 180f);
        return new RoomPlacementEditItem
        {
            key = InternetReleaseShelfPlacementKey,
            // This id intentionally differs from the accidentally merged
            // full-height shelf version. Old distorted saves are ignored and
            // migrate back to the correct shallow five-record display.
            assetId = "internet_release_shelf_5_row",
            visualRect = new Rect(position - size * .5f, size),
            position = position,
            scale = 1f,
            size = size,
            supportsSizeEditing = true,
            sortingOrder = hasInternetReleaseShelfOverride
                ? internetReleaseShelfRuntimeSortingOrder : -10,
            hidden = internetReleaseShelfHidden
        };
    }

    private RoomPlacementEditItem ResolveInternetComputerScreenOverlay()
    {
        RoomDecorationPlacement computerPlacement;
        var computer = internetDecorations.TryGetValue(
            InternetComputerPlacementKey, out computerPlacement)
            ? computerPlacement.ToEditItem().visualRect
            : new Rect(612.12f, 418.08f, 245.76f, 163.84f);
        // Inner LCD bounds authored from computer_ultrawide_pro_01.png
        // (1536 x 1024). Before the player edits it, the overlay follows the
        // computer's current position and scale automatically.
        var defaultRect = new Rect(
            computer.x + computer.width * (86f / 1536f),
            computer.y + computer.height * (150f / 1024f),
            computer.width * (1176f / 1536f),
            computer.height * (484f / 1024f));
        var size = hasInternetComputerScreenOverlayOverride &&
                   internetComputerScreenOverlayRuntimeSize.x > 0f &&
                   internetComputerScreenOverlayRuntimeSize.y > 0f
            ? internetComputerScreenOverlayRuntimeSize
            : defaultRect.size;
        var position = hasInternetComputerScreenOverlayOverride
            ? internetComputerScreenOverlayRuntimePosition
            : defaultRect.center;
        return new RoomPlacementEditItem
        {
            key = InternetComputerScreenOverlayPlacementKey,
            assetId = "internet_computer_screen_waveform_overlay",
            visualRect = new Rect(position - size * .5f, size),
            position = position,
            scale = 1f,
            size = size,
            supportsSizeEditing = true,
            sortingOrder = hasInternetComputerScreenOverlayOverride
                ? internetComputerScreenOverlayRuntimeSortingOrder : 21,
            hidden = internetComputerScreenOverlayHidden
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

    private RoomPlacementEditItem ResolveSfxSamplerDevicePlacement(
        bool internet)
    {
        var hasOverride = internet ? hasInternetSfxSamplerDeviceOverride :
            hasSfxSamplerDeviceOverride;
        var defaultPosition = internet
            ? new Vector2(1080f, 610f)
            : new Vector2(1068f, 561f);
        var position = hasOverride
            ? internet
                ? internetSfxSamplerDeviceRuntimePosition
                : sfxSamplerDeviceRuntimePosition
            : defaultPosition;
        var scale = hasOverride
            ? internet
                ? internetSfxSamplerDeviceRuntimeScale
                : sfxSamplerDeviceRuntimeScale
            : 1f;
        var sortingOrder = hasOverride
            ? internet
                ? internetSfxSamplerDeviceRuntimeSortingOrder
                : sfxSamplerDeviceRuntimeSortingOrder
            : 34;
        var size = new Vector2(116f, 80f) * scale;
        return new RoomPlacementEditItem
        {
            key = SfxSamplerDevicePlacementKey,
            assetId = "sfx_sampler_device",
            visualRect = new Rect(position - size * .5f, size),
            position = position,
            scale = scale,
            sortingOrder = sortingOrder,
            hidden = internet
                ? internetSfxSamplerDeviceEditHidden
                : sfxSamplerDeviceEditHidden
        };
    }

    private RoomPlacementEditItem ResolveInternetSfxShelfDisplay()
    {
        RoomDecorationPlacement shelfPlacement;
        var shelf = internetDecorations.TryGetValue(
            InternetCollectionShelfPlacementKey, out shelfPlacement)
            ? shelfPlacement.ToEditItem().visualRect
            : new Rect(32f, 190f, 596f, 650f);
        var baseRect = new Rect(shelf.x + shelf.width * .062f,
            shelf.y + shelf.height * .095f, shelf.width * .876f,
            shelf.height * .265f);
        var scale = hasInternetSfxShelfDisplayOverride
            ? internetSfxShelfDisplayRuntimeScale : 1f;
        var size = baseRect.size * scale;
        var position = hasInternetSfxShelfDisplayOverride
            ? internetSfxShelfDisplayRuntimePosition : baseRect.center;
        return new RoomPlacementEditItem
        {
            key = InternetSfxShelfDisplayPlacementKey,
            assetId = "internet_sfx_collection_display",
            visualRect = new Rect(position - size * .5f, size),
            position = position,
            scale = scale,
            sortingOrder = hasInternetSfxShelfDisplayOverride
                ? internetSfxShelfDisplayRuntimeSortingOrder : 99,
            hidden = internetSfxShelfDisplayHidden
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
