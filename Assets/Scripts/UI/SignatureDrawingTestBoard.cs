using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Development-only 520x520 UGUI truth test. It is intentionally isolated
/// from the record-store flow so pointer fidelity is proven before integration.
/// </summary>
public sealed class SignatureDrawingTestBoard : MonoBehaviour
{
    private GameObject signingCanvas;
    private RectTransform canvasRect;
    private SignatureDrawingController controller;
    private GameObject debugOverlay;
    private RectTransform pointerMarker;
    private RectTransform visualMarker;
    private Text debugText;
    private bool debugVisible = true;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallTestBoard()
    {
        if (FindAnyObjectByType<SignatureDrawingTestBoard>() != null) return;
        var host = new GameObject("Signature Drawing Test Board Host");
        DontDestroyOnLoad(host);
        host.AddComponent<SignatureDrawingTestBoard>();
    }
#endif

    private void Start()
    {
        // The formal signing page now owns the UGUI drawing layer. Keep this
        // isolated truth-test available on demand without covering normal play.
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F9))
        {
            if (signingCanvas == null)
                BuildBoard();
            else signingCanvas.SetActive(!signingCanvas.activeSelf);
        }
        if (signingCanvas == null || !signingCanvas.activeSelf) return;

        if (Input.GetKeyDown(KeyCode.F8))
        {
            debugVisible = !debugVisible;
            if (debugOverlay != null) debugOverlay.SetActive(debugVisible);
        }
        if (Input.GetKeyDown(KeyCode.C)) controller.Clear();
        UpdateDebugReadout();
    }

    private void BuildBoard()
    {
        if (signingCanvas != null) return;
        EnsureEventSystem();

        signingCanvas = new GameObject("SigningCanvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        signingCanvas.transform.SetParent(transform, false);
        var canvas = signingCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        var scaler = signingCanvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1180f, 760f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = .5f;
        canvasRect = signingCanvas.GetComponent<RectTransform>();

        var shade = CreateRect("Backdrop", canvasRect, Vector2.zero,
            Vector2.one, Vector2.zero, Vector2.zero);
        AddImage(shade, new Color(.008f, .006f, .016f, .94f), false);

        var albumRoot = CreateRect("AlbumRoot", canvasRect,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            Vector2.zero, new Vector2(520f, 520f));

        var cover = CreateRect("AlbumCover", albumRoot, Vector2.zero,
            Vector2.one, Vector2.zero, Vector2.zero);
        var coverImage = AddImage(cover, new Color(.96f, .95f, .92f), false);
        var outline = coverImage.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(.95f, .18f, .52f, 1f);
        outline.effectDistance = new Vector2(3f, -3f);

        CreateRect("ReferenceSignature", albumRoot, Vector2.zero,
            Vector2.one, Vector2.zero, Vector2.zero);
        var strokeLayer = CreateRect("PlayerStrokeLayer", albumRoot,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var allowedArea = CreateRect("AllowedArea", albumRoot,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var inputImage = AddImage(allowedArea, new Color(1f, 1f, 1f, 0f), true);
        inputImage.raycastTarget = true;
        CreateRect("ForbiddenArea", albumRoot, Vector2.zero,
            Vector2.one, Vector2.zero, Vector2.zero);

        controller = allowedArea.gameObject.AddComponent<SignatureDrawingController>();
        controller.Initialize(albumRoot, strokeLayer, canvas);

        var heading = CreateText("Heading", canvasRect,
            "UGUI SIGNATURE INPUT TRUTH TEST",
            25, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        SetRect(heading.rectTransform, new Vector2(.5f, 1f),
            new Vector2(.5f, 1f), new Vector2(0f, -45f),
            new Vector2(760f, 40f));
        var instructions = CreateText("Instructions", canvasRect,
            "DRAW: ↑ ↓ ← → ↖ ↗ ↙ ↘   •   FAST CIRCLE   •   ZIGZAG   •   SLOW SIGNATURE\n" +
            "C CLEAR   •   F8 DEBUG   •   F9 HIDE/SHOW",
            14, FontStyle.Bold, TextAnchor.MiddleCenter,
            new Color(.78f, .72f, .88f));
        SetRect(instructions.rectTransform, new Vector2(.5f, 0f),
            new Vector2(.5f, 0f), new Vector2(0f, 43f),
            new Vector2(1060f, 54f));

        debugOverlay = new GameObject("DebugOverlay", typeof(RectTransform));
        var debugRect = debugOverlay.GetComponent<RectTransform>();
        debugRect.SetParent(canvasRect, false);
        debugRect.anchorMin = Vector2.zero;
        debugRect.anchorMax = Vector2.one;
        debugRect.offsetMin = Vector2.zero;
        debugRect.offsetMax = Vector2.zero;

        pointerMarker = CreateMarker("PointerLocalToScreen_Red", debugRect,
            new Color(1f, .05f, .08f), 12f);
        visualMarker = CreateMarker("LastVisualPoint_Yellow", debugRect,
            new Color(1f, .86f, .05f), 7f);
        debugText = CreateText("DistanceReadout", debugRect,
            "", 14, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
        SetRect(debugText.rectTransform, new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(18f, -78f),
            new Vector2(390f, 92f));
        debugOverlay.SetActive(debugVisible);
    }

    private void UpdateDebugReadout()
    {
        if (!debugVisible || controller == null || debugText == null) return;
        var hasPoints = controller.HasPointerPoint && controller.HasVisualPoint;
        pointerMarker.gameObject.SetActive(hasPoints);
        visualMarker.gameObject.SetActive(hasPoints);
        if (!hasPoints)
        {
            debugText.text = "RED = POINTER LOCAL → SCREEN\n" +
                             "YELLOW = VISUAL LAST POINT\n" +
                             "Draw inside the board to measure.";
            return;
        }

        PositionMarker(pointerMarker,
            controller.AlbumLocalToScreen(controller.LastPointerLocal));
        PositionMarker(visualMarker,
            controller.AlbumLocalToScreen(controller.LastVisualPoint));
        debugText.text =
            $"PointerLocal:     {FormatPoint(controller.LastPointerLocal)}\n" +
            $"LastVisualPoint:  {FormatPoint(controller.LastVisualPoint)}\n" +
            $"Distance:         {controller.PointerVisualDistance:F4} px";
    }

    private void PositionMarker(RectTransform marker, Vector2 screenPoint)
    {
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, screenPoint, null, out var canvasLocal))
            marker.localPosition = canvasLocal;
    }

    private static string FormatPoint(Vector2 point)
    {
        return $"({point.x:F3}, {point.y:F3})";
    }

    private static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        var eventSystem = new GameObject("Signature Test EventSystem",
            typeof(EventSystem), typeof(StandaloneInputModule));
        DontDestroyOnLoad(eventSystem);
    }

    private static RectTransform CreateRect(string name, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition,
        Vector2 size)
    {
        var gameObject = new GameObject(name, typeof(RectTransform));
        var rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(.5f, .5f);
        if (anchorMin == anchorMax)
        {
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }
        else
        {
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
        return rect;
    }

    private static Image AddImage(RectTransform rect, Color color,
        bool raycastTarget)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        return image;
    }

    private static Text CreateText(string name, Transform parent, string value,
        int size, FontStyle style, TextAnchor alignment, Color color)
    {
        var gameObject = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Text));
        var text = gameObject.GetComponent<Text>();
        text.rectTransform.SetParent(parent, false);
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = color;
        text.text = value;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform CreateMarker(string name, Transform parent,
        Color color, float size)
    {
        var marker = CreateRect(name, parent, new Vector2(.5f, .5f),
            new Vector2(.5f, .5f), Vector2.zero, new Vector2(size, size));
        AddImage(marker, color, false);
        return marker;
    }

    private static void SetRect(RectTransform rect, Vector2 anchorMin,
        Vector2 anchorMax, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
