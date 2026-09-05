using UnityEngine;

/// <summary>
/// Owns low-key motion for objects that have been separated from the immutable
/// room background. ShowMeTheRapDemo renders the object layers from the values
/// exposed here.
/// </summary>
public sealed class RoomAnimationController : MonoBehaviour
{
    private Transform animationLayerRoot;
    private Light studioLampLight;
    private float elapsed;
    private bool roomVisible;

    public float Elapsed => elapsed;
    public float LampIntensity => EvaluateLampIntensity(elapsed, 0f);
    public int CatIdleFrameIndex => EvaluateCatIdleFrame(elapsed);
    public float MonitorScroll01 => Mathf.Repeat(elapsed * .035f, 1f);
    public bool IsRunning => roomVisible;
    public Light StudioLampLight => studioLampLight;

    private void Awake()
    {
        EnsureDynamicHierarchy();
    }

    private void Update()
    {
        if (!roomVisible) return;

        elapsed += Time.unscaledDeltaTime;
        if (studioLampLight != null)
            studioLampLight.intensity = LampIntensity;
    }

    public void StartRoomAnimation()
    {
        EnsureDynamicHierarchy();
        elapsed = 0f;
        SetRoomVisible(true);
    }

    public void StopRoomAnimation() => SetRoomVisible(false);

    public void SetRoomVisible(bool visible)
    {
        if (roomVisible == visible && animationLayerRoot != null &&
            animationLayerRoot.gameObject.activeSelf == visible)
            return;
        roomVisible = visible;
        if (animationLayerRoot != null)
            animationLayerRoot.gameObject.SetActive(visible);
        if (studioLampLight != null)
            studioLampLight.enabled = visible;
    }

    public static float EvaluateLampIntensity(float time, float phase)
    {
        // A slow, asymmetric two-wave blend avoids a mechanical pulse while
        // staying strictly inside the requested 0.85–1.0 intensity range.
        var slowBreath = .5f + .5f * Mathf.Sin(time * 1.82f + phase);
        var filamentDrift = .5f + .5f * Mathf.Sin(time * .73f + phase * 1.7f);
        return Mathf.Lerp(.85f, 1f,
            Mathf.Clamp01(slowBreath * .82f + filamentDrift * .18f));
    }

    public static int EvaluateCatIdleFrame(float time)
    {
        // The complete cat is swapped at 2 FPS. No body-part transform, scale,
        // translation, or overlay participates in the animation.
        return Mathf.FloorToInt(Mathf.Max(0f, time) * 2f) % 4;
    }

    private void EnsureDynamicHierarchy()
    {
        var roomRoot = EnsureChild(transform, "Room");
        var animalLayer = EnsureChild(roomRoot, "AnimalLayer");
        var catRoot = EnsureChild(animalLayer, "CatRoot");
        EnsureChild(catRoot, "Shadow");
        EnsureChild(catRoot, "CatSprite");

        if (animationLayerRoot == null)
            animationLayerRoot = EnsureChild(roomRoot, "AnimationLayer");
        var monitor = EnsureChild(animationLayerRoot, "MonitorAnimation");
        EnsureChild(monitor, "ScreenOverlay");
        EnsureChild(animationLayerRoot, "DustParticle");
        var lampRoot = EnsureChild(animationLayerRoot, "LampAnimation");
        EnsureChild(lampRoot, "GlowOverlay");

        var lightTransform = EnsureChild(lampRoot, "StudioLampLight");
        studioLampLight = lightTransform.GetComponent<Light>();
        if (studioLampLight == null)
            studioLampLight = lightTransform.gameObject.AddComponent<Light>();
        studioLampLight.type = LightType.Point;
        studioLampLight.color = new Color(1f, .63f, .34f);
        studioLampLight.range = 8f;
        studioLampLight.intensity = .9f;
        studioLampLight.shadows = LightShadows.None;
        // The room is drawn with IMGUI, so its visible illumination comes from
        // the matching overlay. Excluding scene layers prevents this semantic
        // Unity Light from accidentally changing unrelated 3D content.
        studioLampLight.cullingMask = 0;
    }

    private static Transform EnsureChild(Transform parent, string childName)
    {
        var child = parent.Find(childName);
        if (child != null) return child;
        var childObject = new GameObject(childName);
        childObject.transform.SetParent(parent, false);
        return childObject.transform;
    }
}
