using UnityEngine;

public enum RoomEquipmentSlotType
{
    Microphone,
    Computer,
    Midi,
    Speaker,
    Chair,
    Mixer,
    FxRack,
    SampleRack,
    Shelf
}

/// <summary>
/// Data-only description of one replaceable studio object. Adding future
/// equipment requires a new definition and visual asset; room layout code does
/// not need to change.
/// </summary>
[CreateAssetMenu(fileName = "EquipmentDefinition",
    menuName = "Show Me The Rap/Room/Equipment Definition")]
public sealed class EquipmentDefinition : ScriptableObject
{
    public string id = "";
    public string displayName = "";
    public string category = "";
    public GameObject prefab;
    public Sprite sprite;
    public RoomEquipmentSlotType slotType;
    [TextArea] public string unlockCondition = "";
    public int price;
    [TextArea] public string functionalEffects = "";
    [Min(0)] public int visualLevel;
    [TextArea] public string description = "";
    public RoomPlacementProfile roomPlacement;

    [System.NonSerialized] private Texture2D runtimeTexture;

    public Texture2D DisplayTexture => sprite != null
        ? sprite.texture : runtimeTexture;

    public void SetRuntimeTexture(Texture2D texture) =>
        runtimeTexture = texture;
}
