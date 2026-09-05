using System;
using UnityEngine;

/// <summary>
/// Explicit art-authored placement data. Values are expressed in source-room
/// pixels and never inferred from Sprite bounds or source texture resolution.
/// </summary>
[Serializable]
public struct RoomPlacementProfile
{
    public Vector2 authoredDisplaySizePixels;
    public Vector2 contactPointPixels;
    public Vector2 localOffsetPixels;
    [Min(.01f)] public float displayScale;
    public int sortingOffset;
    public bool invalidPerspective;
    public Vector2 shadowSizePixels;
    public Vector2 shadowOffsetPixels;
    [Range(0f, 1f)] public float shadowOpacity;

    public bool IsConfigured => authoredDisplaySizePixels.x > 0f &&
                                authoredDisplaySizePixels.y > 0f &&
                                displayScale > 0f;

    public static RoomPlacementProfile Create(Vector2 displaySize,
        Vector2 contactPoint, float scale, Vector2 shadowSize,
        Vector2 shadowOffset, float shadowAlpha, int sortingOffset = 0,
        bool invalidPerspective = false)
    {
        return new RoomPlacementProfile
        {
            authoredDisplaySizePixels = displaySize,
            contactPointPixels = contactPoint,
            localOffsetPixels = Vector2.zero,
            displayScale = scale,
            sortingOffset = sortingOffset,
            invalidPerspective = invalidPerspective,
            shadowSizePixels = shadowSize,
            shadowOffsetPixels = shadowOffset,
            shadowOpacity = shadowAlpha
        };
    }
}

/// <summary>
/// One fixed room mount point. This is an authored composition value, not an
/// automatically discovered or fitted position.
/// </summary>
[Serializable]
public struct RoomSlotPlacement
{
    public Vector2 anchorPoint;
    [Min(.01f)] public float defaultScale;
    public int sortingOrder;
    public RoomPlacementSurface surface;
    public Rect visualSafeRect;
    public Vector2 hotspotSizePixels;
    public Vector2 hotspotOffsetPixels;

    public static RoomSlotPlacement Create(Vector2 anchor, float scale,
        int order, Vector2 hotspotSize, Vector2 hotspotOffset)
    {
        return Create(anchor, scale, order, RoomPlacementSurface.Desk,
            default(Rect), hotspotSize, hotspotOffset);
    }

    public static RoomSlotPlacement Create(Vector2 anchor, float scale,
        int order, RoomPlacementSurface placementSurface, Rect safeRect,
        Vector2 hotspotSize, Vector2 hotspotOffset)
    {
        return new RoomSlotPlacement
        {
            anchorPoint = anchor,
            defaultScale = scale,
            sortingOrder = order,
            surface = placementSurface,
            visualSafeRect = safeRect,
            hotspotSizePixels = hotspotSize,
            hotspotOffsetPixels = hotspotOffset
        };
    }
}

public enum RoomPlacementSurface
{
    Floor,
    Desk,
    Wall
}

public struct ResolvedRoomPlacement
{
    public Rect visualRect;
    public Rect shadowRect;
    public Rect hotspotRect;
    public Vector2 slotAnchor;
    public Vector2 spriteContactPoint;
    public float scale;
    public int sortingOrder;
    public float shadowOpacity;
    public bool invalidPerspective;
}

public static class RoomPlacementResolver
{
    /// <summary>
    /// Resolves only explicit configuration. localOffsetPixels moves the
    /// variant's effective slot anchor; the Sprite contact point must still
    /// land exactly on that effective anchor.
    /// </summary>
    public static ResolvedRoomPlacement Resolve(RoomSlotPlacement slot,
        RoomPlacementProfile asset)
    {
        var scale = Mathf.Max(.01f, slot.defaultScale) *
                    Mathf.Max(.01f, asset.displayScale);
        var size = asset.authoredDisplaySizePixels * scale;
        var effectiveAnchor = slot.anchorPoint + asset.localOffsetPixels;
        var scaledContact = asset.contactPointPixels * scale;
        var topLeft = effectiveAnchor - scaledContact;
        var shadowSize = asset.shadowSizePixels * scale;
        var shadowCenter = effectiveAnchor +
                           asset.shadowOffsetPixels * scale;
        var hotspotCenter = effectiveAnchor + slot.hotspotOffsetPixels;

        return new ResolvedRoomPlacement
        {
            visualRect = new Rect(topLeft, size),
            shadowRect = new Rect(shadowCenter - shadowSize * .5f,
                shadowSize),
            hotspotRect = new Rect(hotspotCenter -
                slot.hotspotSizePixels * .5f, slot.hotspotSizePixels),
            slotAnchor = effectiveAnchor,
            spriteContactPoint = topLeft + scaledContact,
            scale = scale,
            sortingOrder = slot.sortingOrder + asset.sortingOffset,
            shadowOpacity = asset.shadowOpacity,
            invalidPerspective = asset.invalidPerspective
        };
    }
}
