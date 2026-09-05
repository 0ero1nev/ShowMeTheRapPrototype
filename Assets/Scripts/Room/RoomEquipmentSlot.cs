using UnityEngine;

/// <summary>
/// A fixed room mount point. It deliberately exposes no dragging, grid,
/// collision, or arbitrary rotation API.
/// </summary>
public sealed class RoomEquipmentSlot : MonoBehaviour
{
    [SerializeField] private RoomEquipmentSlotType slotType;
    [SerializeField] private RoomSlotPlacement slotPlacement;
    [SerializeField] private Vector3 fixedLocalPosition;
    [SerializeField] private Vector3 fixedLocalEulerAngles;
    [SerializeField] private Vector3 fixedLocalScale = Vector3.one;
    [SerializeField] private string currentEquipmentId = "";

    private GameObject currentVisual;
    private EquipmentDefinition currentDefinition;
    private bool hasRuntimePlacementOverride;
    private Vector2 runtimeAnchor;
    private float runtimeScale = 1f;
    private int runtimeSortingOrder;
    private bool editHidden;

    public RoomEquipmentSlotType SlotType => slotType;
    public RoomSlotPlacement SlotPlacement => slotPlacement;
    public RoomPlacementSurface PlacementSurface => slotPlacement.surface;
    public Rect VisualSafeRect => slotPlacement.visualSafeRect;
    public ResolvedRoomPlacement ResolvedPlacement
    {
        get
        {
            if (currentDefinition == null)
                return default(ResolvedRoomPlacement);
            var effectiveSlot = slotPlacement;
            if (hasRuntimePlacementOverride)
            {
                effectiveSlot.anchorPoint = runtimeAnchor -
                    currentDefinition.roomPlacement.localOffsetPixels;
                effectiveSlot.defaultScale = runtimeScale /
                    Mathf.Max(.01f,
                        currentDefinition.roomPlacement.displayScale);
                effectiveSlot.sortingOrder = runtimeSortingOrder -
                    currentDefinition.roomPlacement.sortingOffset;
            }
            return RoomPlacementResolver.Resolve(effectiveSlot,
                currentDefinition.roomPlacement);
        }
    }
    public Rect SourcePixelRect => ResolvedPlacement.visualRect;
    public Rect ShadowPixelRect => ResolvedPlacement.shadowRect;
    public Rect HotspotPixelRect => ResolvedPlacement.hotspotRect;
    public Vector2 BaseAnchorPoint => slotPlacement.anchorPoint;
    public Vector2 AnchorPoint => ResolvedPlacement.slotAnchor;
    public Vector2 SpriteContactPoint => ResolvedPlacement.spriteContactPoint;
    public float ResolvedScale => ResolvedPlacement.scale;
    public int ResolvedSortingOrder => ResolvedPlacement.sortingOrder;
    public float ShadowOpacity => ResolvedPlacement.shadowOpacity;
    public bool InvalidPerspective => ResolvedPlacement.invalidPerspective;
    public bool EditHidden => editHidden;
    public string CurrentEquipmentId => currentEquipmentId;
    public EquipmentDefinition CurrentDefinition => currentDefinition;
    public Texture2D DisplayTexture => currentDefinition == null
        ? null : currentDefinition.DisplayTexture;

    public void Configure(RoomEquipmentSlotType type,
        RoomSlotPlacement placement)
    {
        slotType = type;
        slotPlacement = placement;
        fixedLocalPosition = transform.localPosition;
        fixedLocalEulerAngles = transform.localEulerAngles;
        fixedLocalScale = transform.localScale;
        RestoreFixedTransform();
    }

    public bool ApplyDefinition(EquipmentDefinition definition)
    {
        if (definition == null || definition.slotType != slotType)
            return false;

        if (!string.Equals(currentEquipmentId, definition.id,
                System.StringComparison.Ordinal))
            ClearRuntimePlacementOverride();
        ClearVisual();
        currentDefinition = definition;
        currentEquipmentId = definition.id ?? "";
        if (definition.prefab != null)
        {
            currentVisual = Instantiate(definition.prefab, transform, false);
            currentVisual.name = definition.prefab.name;
            currentVisual.transform.localPosition = Vector3.zero;
            currentVisual.transform.localRotation = Quaternion.identity;
            currentVisual.transform.localScale = Vector3.one;
            // The existing game shell still presents the room through IMGUI.
            // Keep real SpriteRenderer/Collider prefab instances in the layer
            // hierarchy, but let the IMGUI adapter draw the same Sprite once.
            // When the shell moves to an orthographic camera this bridge can
            // be removed without changing definitions, prefabs or save data.
            var renderers = currentVisual.GetComponentsInChildren<
                SpriteRenderer>(true);
            for (var i = 0; i < renderers.Length; i++)
                renderers[i].forceRenderingOff = true;
            var colliders = currentVisual.GetComponentsInChildren<
                Collider2D>(true);
            for (var i = 0; i < colliders.Length; i++)
                colliders[i].enabled = false;
        }
        RestoreFixedTransform();
        return true;
    }

    public void ClearEquipment()
    {
        ClearVisual();
        currentDefinition = null;
        currentEquipmentId = "";
        ClearRuntimePlacementOverride();
        RestoreFixedTransform();
    }

    public void ApplyRuntimePlacement(Vector2 anchor, float scale,
        int sortingOrder, bool hidden)
    {
        hasRuntimePlacementOverride = true;
        runtimeAnchor = anchor;
        runtimeScale = Mathf.Max(.05f, scale);
        runtimeSortingOrder = sortingOrder;
        editHidden = hidden;
    }

    public void ResetRuntimePlacement()
    {
        ClearRuntimePlacementOverride();
    }

    public void SetEditHidden(bool hidden)
    {
        editHidden = hidden;
    }

    private void ClearRuntimePlacementOverride()
    {
        hasRuntimePlacementOverride = false;
        runtimeAnchor = Vector2.zero;
        runtimeScale = 1f;
        runtimeSortingOrder = 0;
        editHidden = false;
    }

    public void RestoreFixedTransform()
    {
        transform.localPosition = fixedLocalPosition;
        transform.localEulerAngles = fixedLocalEulerAngles;
        transform.localScale = fixedLocalScale;
    }

    private void ClearVisual()
    {
        if (currentVisual == null) return;
        if (Application.isPlaying) Destroy(currentVisual);
        else DestroyImmediate(currentVisual);
        currentVisual = null;
    }
}
