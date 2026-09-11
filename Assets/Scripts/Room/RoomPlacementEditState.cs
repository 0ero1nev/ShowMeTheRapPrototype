using System;
using UnityEngine;

[Serializable]
public sealed class RoomPlacementEditState
{
    public RoomPlacementEditEntry[] items = Array.Empty<RoomPlacementEditEntry>();
}

[Serializable]
public sealed class RoomPlacementEditEntry
{
    public string key = "";
    public string assetId = "";
    public Vector2 position;
    public float scale = 1f;
    public Vector2 size;
    public int sortingOrder;
    public bool hidden;
}

public struct RoomPlacementEditItem
{
    public string key;
    public string assetId;
    public Rect visualRect;
    public Vector2 position;
    public float scale;
    public Vector2 size;
    public bool supportsSizeEditing;
    public int sortingOrder;
    public bool hidden;
}
