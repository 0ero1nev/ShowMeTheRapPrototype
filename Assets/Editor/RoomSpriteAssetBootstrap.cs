using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Creates the authored Sprite/Prefab/EquipmentDefinition assets used by the
/// modular room. It is intentionally idempotent: existing prefabs and custom
/// definition values are preserved.
/// </summary>
[InitializeOnLoad]
public static class RoomSpriteAssetBootstrap
{
    private const string RoomRoot = "Assets/Resources/Room";
    private const string DefinitionRoot = RoomRoot + "/Definitions";
    private const string PrefabRoot = RoomRoot + "/Prefabs";
    private const string CatClipPath = RoomRoot +
        "/Animated/Cat_Idle.anim";
    private const string CatControllerPath = RoomRoot +
        "/Animated/Cat_Idle.controller";

    static RoomSpriteAssetBootstrap()
    {
        EditorApplication.delayCall += EnsurePhaseOneAssets;
    }

    [MenuItem("Show Me The Rap/Room/Rebuild Phase 1 Sprite Assets")]
    public static void EnsurePhaseOneAssets()
    {
        EnsureFolder(RoomRoot, "Definitions");
        EnsureFolder(RoomRoot, "Prefabs");
        EnsureFolder(RoomRoot, "Furniture");

        CreateEquipment("mic_condenser_01", "二手电容麦",
            RoomEquipmentSlotType.Microphone,
            RoomRoot + "/Equipment/mic_condenser_01.png", false);
        CreateEquipment("computer_old_01", "旧电脑",
            RoomEquipmentSlotType.Computer,
            RoomRoot + "/Equipment/computer_old_body_01.png", true);
        CreateEquipment("midi_small_01", "小型 MIDI 键盘",
            RoomEquipmentSlotType.Midi,
            RoomRoot + "/Equipment/midi_small_01.png", false);
        CreateEquipment("speaker_monitor_01", "旧监听音箱",
            RoomEquipmentSlotType.Speaker,
            RoomRoot + "/Equipment/speaker_monitor_01.png", false);
        CreateEquipment("studio_collection_shelf_01", "三层收藏架",
            RoomEquipmentSlotType.Shelf,
            RoomRoot +
            "/Furniture/Chapter1/studio_collection_shelf_chapter1_right_01.png",
            false);

        CreateCatPrefab();
        CreateLampPrefab();
        ConfigureTexture(RoomRoot + "/Animated/cat_idle_01.png", true);
        ConfigureTexture(RoomRoot + "/Animated/cat_idle_02.png", true);
        ConfigureTexture(RoomRoot + "/Animated/cat_idle_03.png", true);
        ConfigureTexture(RoomRoot + "/Animated/cat_idle_04.png", true);
        ConfigureTexture(RoomRoot + "/Animated/cat_shadow_01.png", true);
        ConfigureTexture(RoomRoot + "/Decoration/lamp_hanging_01.png", true);
        ConfigureTexture(RoomRoot +
            "/Background/room_background_layer_v2.png", false);
        AssetDatabase.SaveAssets();
    }

    private static void CreateEquipment(string id, string displayName,
        RoomEquipmentSlotType slotType, string texturePath,
        bool computerStructure)
    {
        ConfigureTexture(texturePath, true);
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(texturePath);
        if (sprite == null) return;

        var prefabPath = PrefabRoot + "/" + id + ".prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            var root = new GameObject(id);
            if (computerStructure)
            {
                var body = new GameObject("ComputerBody");
                body.transform.SetParent(root.transform, false);
                body.AddComponent<SpriteRenderer>().sprite = sprite;
                var screen = new GameObject("ScreenOverlay");
                screen.transform.SetParent(root.transform, false);
            }
            else
            {
                root.AddComponent<SpriteRenderer>().sprite = sprite;
            }
            root.AddComponent<Animator>();
            root.AddComponent<BoxCollider2D>();
            prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }
        EnsureEquipmentContactShadow(prefabPath);
        prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

        var definitionPath = DefinitionRoot + "/" + id + ".asset";
        var definition = AssetDatabase.LoadAssetAtPath<EquipmentDefinition>(
            definitionPath);
        if (definition == null)
        {
            definition = ScriptableObject.CreateInstance<EquipmentDefinition>();
            AssetDatabase.CreateAsset(definition, definitionPath);
        }
        definition.id = id;
        definition.displayName = displayName;
        definition.category = slotType.ToString();
        definition.slotType = slotType;
        definition.sprite = sprite;
        definition.prefab = prefab;
        definition.visualLevel = Mathf.Max(1, definition.visualLevel);
        definition.roomPlacement = PlacementFor(id);
        EditorUtility.SetDirty(definition);
    }

    private static void EnsureEquipmentContactShadow(string prefabPath)
    {
        var shadowSprite = LoadSprite(RoomRoot +
            "/Animated/cat_shadow_01.png");
        if (shadowSprite == null) return;
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var shadow = root.transform.Find("Shadow");
            if (shadow == null)
            {
                var shadowObject = AddSpriteChild(root.transform, "Shadow",
                    shadowSprite, -1);
                shadow = shadowObject.transform;
            }
            var renderer = shadow.GetComponent<SpriteRenderer>();
            if (renderer == null)
                renderer = shadow.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = shadowSprite;
            renderer.sortingOrder = -1;
            renderer.color = new Color(1f, 1f, 1f, .2f);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static RoomPlacementProfile PlacementFor(string id)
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

    private static void CreateCatPrefab()
    {
        var prefabPath = PrefabRoot + "/Cat.prefab";
        var shadow = LoadSprite(RoomRoot + "/Animated/cat_shadow_01.png");
        var frames = new[]
        {
            LoadSprite(RoomRoot + "/Animated/cat_idle_01.png"),
            LoadSprite(RoomRoot + "/Animated/cat_idle_02.png"),
            LoadSprite(RoomRoot + "/Animated/cat_idle_03.png"),
            LoadSprite(RoomRoot + "/Animated/cat_idle_04.png")
        };
        if (shadow == null) return;
        for (var i = 0; i < frames.Length; i++)
            if (frames[i] == null) return;

        var controller = CreateCatAnimator(frames);

        var root = new GameObject("CatRoot");
        var shadowObject = AddSpriteChild(root.transform, "Shadow", shadow, 0);
        shadowObject.transform.localPosition = new Vector3(0f, -.56f, 0f);
        AddSpriteChild(root.transform, "CatSprite", frames[0], 1);
        root.AddComponent<Animator>().runtimeAnimatorController = controller;
        var collider = root.AddComponent<BoxCollider2D>();
        collider.size = new Vector2(1.8f, .96f);
        collider.offset = new Vector2(0f, -.05f);
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    private static RuntimeAnimatorController CreateCatAnimator(Sprite[] frames)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(CatClipPath);
        if (clip == null)
        {
            clip = new AnimationClip { name = "Cat_Idle", frameRate = 2f };
            AssetDatabase.CreateAsset(clip, CatClipPath);
        }
        clip.frameRate = 2f;
        var binding = new EditorCurveBinding
        {
            path = "CatSprite",
            type = typeof(SpriteRenderer),
            propertyName = "m_Sprite"
        };
        var keys = new ObjectReferenceKeyframe[frames.Length + 1];
        for (var i = 0; i < frames.Length; i++)
            keys[i] = new ObjectReferenceKeyframe
            {
                time = i * .5f,
                value = frames[i]
            };
        keys[frames.Length] = new ObjectReferenceKeyframe
        {
            time = frames.Length * .5f,
            value = frames[0]
        };
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(
            CatControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(
                CatControllerPath);
        var stateMachine = controller.layers[0].stateMachine;
        AnimatorState idleState = null;
        var states = stateMachine.states;
        for (var i = 0; i < states.Length; i++)
            if (states[i].state.name == "Cat_Idle")
            {
                idleState = states[i].state;
                break;
            }
        if (idleState == null)
            idleState = stateMachine.AddState("Cat_Idle");
        idleState.motion = clip;
        stateMachine.defaultState = idleState;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void CreateLampPrefab()
    {
        var prefabPath = PrefabRoot + "/Lamp.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
            return;
        var sprite = LoadSprite(RoomRoot +
            "/Decoration/lamp_hanging_01.png");
        if (sprite == null) return;
        var root = new GameObject("LampRoot");
        AddSpriteChild(root.transform, "LampSprite", sprite, 0);
        var glow = new GameObject("GlowOverlay");
        glow.transform.SetParent(root.transform, false);
        root.AddComponent<Animator>();
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    private static Sprite LoadSprite(string path)
    {
        ConfigureTexture(path, true);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static GameObject AddSpriteChild(Transform parent, string childName,
        Sprite sprite, int sortingOrder)
    {
        var child = new GameObject(childName);
        child.transform.SetParent(parent, false);
        var renderer = child.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = sortingOrder;
        return child;
    }

    private static void ConfigureTexture(string path, bool asSprite)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        var desiredType = asSprite
            ? TextureImporterType.Sprite : TextureImporterType.Default;
        var changed = importer.textureType != desiredType ||
                      importer.mipmapEnabled || importer.filterMode !=
                      FilterMode.Point || importer.textureCompression !=
                      TextureImporterCompression.Uncompressed;
        if (!changed) return;
        importer.textureType = desiredType;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.alphaIsTransparency = asSprite;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }

    private static void EnsureFolder(string parent, string child)
    {
        var path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }
}
