using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Minimal realtime drawing surface for the record-store signing pages.
/// The active path is Input.mousePosition -> AlbumRoot local -> line vertex.
/// </summary>
public sealed class RecordStoreSigningDrawingLayer : MonoBehaviour
{
    private const float LogicalWidth = 1180f;
    private const float LogicalHeight = 760f;

    private GameObject canvasObject;
    private Canvas drawingCanvas;
    private RectTransform canvasRect;
    private RectTransform albumRoot;
    private RectTransform referenceLayer;
    private RectTransform playerStrokeLayer;
    private UILineDrawer centerProbe;
    private SignatureDrawingController controller;
    private GameObject debugRoot;
    private RectTransform rawMarker;
    private RectTransform convertedMarker;
    private RectTransform drawingMarker;
    private RectTransform visualMarker;
    private Text debugText;
    private bool debugVisible;

    public int Revision => controller != null ? controller.Revision : 0;
    public bool IsDrawing => controller != null && controller.IsDrawing;
    public bool DebugVisible => debugVisible;
    public bool InputEnabled => controller != null && controller.InputEnabled;
    public bool LastPollInside => controller != null && controller.LastPollInside;
    public int StrokeCount => controller != null ? controller.StrokeCount : 0;
    public int PointCount => controller != null ? controller.PointCount : 0;
    public int VisualVertexCount => controller != null
        ? controller.VisualVertexCount : 0;
    public string PointerPhase => controller != null
        ? controller.LastPointerPhase : "NO CONTROLLER";

    public void Show(Rect logicalAlbumRect, bool inputEnabled,
        bool oneStrokeOnly, List<List<Vector2>> referenceStrokes,
        bool referenceVisible)
    {
        EnsureBuilt();
        if (!canvasObject.activeSelf) canvasObject.SetActive(true);

        // CanvasScaler.Expand uses the same min(width/1180, height/760)
        // scale as the legacy root GUI.matrix. Both systems share the screen
        // center, so only this logical center mapping is required.
        albumRoot.anchoredPosition = new Vector2(
            logicalAlbumRect.center.x - LogicalWidth * .5f,
            LogicalHeight * .5f - logicalAlbumRect.center.y);
        albumRoot.sizeDelta = logicalAlbumRect.size;
        albumRoot.localRotation = Quaternion.identity;

        controller.SetOneStrokeOnly(oneStrokeOnly);
        controller.SetInputEnabled(inputEnabled);
        if (inputEnabled)
        {
            var current = Event.current;
            var eventDown = current != null &&
                            current.type == EventType.MouseDown &&
                            current.button == 0;
            var eventHeld = current != null &&
                            current.type == EventType.MouseDrag &&
                            current.button == 0;
            var eventUp = current != null &&
                          current.type == EventType.MouseUp &&
                          current.button == 0;
            // Event.current selects the button phase only. The authoritative
            // position still comes from Input.mousePosition and is converted
            // exactly once by RectTransformUtility inside the controller.
            controller.PollMouseInput(eventDown, eventHeld, eventUp);
        }
        // Phase A: reference/template restoration stays disabled. Only the
        // player's local realtime vertices are visible.
        referenceLayer.gameObject.SetActive(false);
    }

    public void Hide()
    {
        if (controller != null) controller.SetInputEnabled(false);
        if (canvasObject != null) canvasObject.SetActive(false);
    }

    public void SetInputEnabled(bool enabled)
    {
        if (controller != null) controller.SetInputEnabled(enabled);
    }

    public void Clear()
    {
        if (controller != null) controller.Clear();
    }

    public List<List<Vector2>> GetLocalStrokes()
    {
        return controller != null
            ? controller.GetLocalStrokes()
            : new List<List<Vector2>>();
    }

    public bool ConsumeStrokeEnded()
    {
        return controller != null && controller.ConsumeStrokeEnded();
    }

    public void RunRendererProbe()
    {
        ReacquireRuntimeRects();
        if (albumRoot == null || playerStrokeLayer == null)
        {
            Debug.LogError("SIGNING RENDERER PROBE: AlbumRoot or " +
                           "PlayerStrokeLayer was not found.");
            return;
        }

        ForceDrawingRectToAlbum(playerStrokeLayer);
        centerProbe = playerStrokeLayer.GetComponent<UILineDrawer>();
        if (centerProbe == null)
            centerProbe = playerStrokeLayer.gameObject.AddComponent<UILineDrawer>();
        centerProbe.color = Color.white;
        centerProbe.enabled = true;
        centerProbe.raycastTarget = false;
        centerProbe.canvasRenderer.SetAlpha(1f);
        centerProbe.SetThickness(4f);
        centerProbe.SetCenterProbe(true);
        playerStrokeLayer.gameObject.SetActive(true);
        playerStrokeLayer.SetAsLastSibling();
        centerProbe.SetVerticesDirty();
        Canvas.ForceUpdateCanvases();

        Debug.Log(
            "SIGNING RENDERER PROBE\n" +
            $"ALBUM rect={RectPoint(albumRoot.rect)} " +
            $"pivot={Point(albumRoot.pivot)} " +
            $"position={Point(albumRoot.position)} " +
            $"anchoredPosition={Point(albumRoot.anchoredPosition)} " +
            $"lossyScale={Point(albumRoot.lossyScale)}\n" +
            $"DRAW LAYER rect={RectPoint(playerStrokeLayer.rect)} " +
            $"pivot={Point(playerStrokeLayer.pivot)} " +
            $"position={Point(playerStrokeLayer.position)} " +
            $"anchoredPosition={Point(playerStrokeLayer.anchoredPosition)} " +
            $"lossyScale={Point(playerStrokeLayer.lossyScale)}\n" +
            $"rectMatch={DrawingRectMatchesAlbum()} " +
            $"centerProbeVertices={centerProbe.GeneratedVertexCount}");
    }

    private void Update()
    {
        if (canvasObject == null || !canvasObject.activeSelf) return;
        if (Input.GetKeyDown(KeyCode.F8))
        {
            debugVisible = !debugVisible;
            debugRoot.SetActive(debugVisible);
        }
        if (debugVisible) UpdateDebug();
    }

    private void EnsureBuilt()
    {
        if (canvasObject != null) return;
        canvasObject = new GameObject("Record Store Signing Canvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        drawingCanvas = canvasObject.GetComponent<Canvas>();
        drawingCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        drawingCanvas.overrideSorting = true;
        drawingCanvas.sortingOrder = 25000;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(LogicalWidth, LogicalHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasRect = canvasObject.GetComponent<RectTransform>();

        albumRoot = CreateRect("AlbumRoot", canvasRect,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            Vector2.zero, new Vector2(520f, 520f));
        CreateStretchRect("AlbumCover", albumRoot);
        referenceLayer = CreateStretchRect("ReferenceSignature", albumRoot);
        playerStrokeLayer = CreateStretchRect("PlayerStrokeLayer", albumRoot);
        ForceDrawingRectToAlbum(playerStrokeLayer);
        centerProbe = playerStrokeLayer.gameObject.AddComponent<UILineDrawer>();
        centerProbe.color = Color.white;
        centerProbe.enabled = true;
        centerProbe.raycastTarget = false;
        centerProbe.canvasRenderer.SetAlpha(1f);
        centerProbe.SetThickness(4f);
        centerProbe.SetCenterProbe(true);
        var allowedArea = CreateStretchRect("AllowedArea", albumRoot);
        var input = allowedArea.gameObject.AddComponent<Image>();
        input.color = new Color(1f, 1f, 1f, 0f);
        input.raycastTarget = false;
        CreateStretchRect("ForbiddenArea", albumRoot);
        playerStrokeLayer.gameObject.SetActive(true);
        playerStrokeLayer.SetAsLastSibling();

        controller = allowedArea.gameObject.AddComponent<SignatureDrawingController>();
        controller.Initialize(albumRoot, playerStrokeLayer, drawingCanvas);
        controller.SetVisualStyle(Color.white, 4f);
        // Formal signing uses polling after AlbumRoot placement. Disable the
        // component callbacks so PointerEvent and Update cannot double-sample.
        controller.enabled = false;
        BuildDebugOverlay();
    }

    private void ForceDrawingRectToAlbum(RectTransform drawRect)
    {
        drawRect.SetParent(albumRoot, false);
        drawRect.anchorMin = Vector2.zero;
        drawRect.anchorMax = Vector2.one;
        drawRect.offsetMin = Vector2.zero;
        drawRect.offsetMax = Vector2.zero;
        drawRect.pivot = albumRoot.pivot;
        drawRect.anchoredPosition = Vector2.zero;
        drawRect.localRotation = Quaternion.identity;
        drawRect.localScale = Vector3.one;
    }

    private void ReacquireRuntimeRects()
    {
        if (albumRoot != null && playerStrokeLayer != null) return;
        var rects = GetComponentsInChildren<RectTransform>(true);
        for (var index = 0; index < rects.Length; index++)
        {
            if (albumRoot == null && rects[index].name == "AlbumRoot")
                albumRoot = rects[index];
            else if (playerStrokeLayer == null &&
                     rects[index].name == "PlayerStrokeLayer")
                playerStrokeLayer = rects[index];
        }
    }

    private void BuildDebugOverlay()
    {
        debugRoot = new GameObject("F8 Coordinate Debug", typeof(RectTransform));
        var root = debugRoot.GetComponent<RectTransform>();
        root.SetParent(canvasRect, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        var panel = CreateRect("Readout", root, new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(590f, -142f),
            new Vector2(1156f, 260f));
        var panelImage = panel.gameObject.AddComponent<Image>();
        panelImage.color = new Color(.005f, .004f, .012f, .94f);
        panelImage.raycastTarget = false;
        debugText = CreateText("Values", panel, 13,
            TextAnchor.UpperLeft, Color.white);
        debugText.rectTransform.anchorMin = Vector2.zero;
        debugText.rectTransform.anchorMax = Vector2.one;
        debugText.rectTransform.offsetMin = new Vector2(10f, 8f);
        debugText.rectTransform.offsetMax = new Vector2(-10f, -8f);

        rawMarker = CreateMarker("RAW_RED", root,
            new Color(1f, .05f, .08f), 13f);
        convertedMarker = CreateMarker("LOCAL_ROUNDTRIP_CYAN", root,
            new Color(.08f, .95f, 1f), 10f);
        drawingMarker = CreateMarker("DRAWING_LOCAL_MAGENTA", root,
            new Color(1f, .12f, 1f), 7f);
        visualMarker = CreateMarker("VISUAL_VERTEX_YELLOW", root,
            new Color(1f, .90f, .05f), 4f);
        debugRoot.SetActive(false);
    }

    private void UpdateDebug()
    {
        var rawScreen = (Vector2)Input.mousePosition;
        var convertedOk = controller.TryScreenToAlbumLocal(rawScreen, null,
            out var convertedLocal);
        var convertedScreen = convertedOk
            ? controller.AlbumLocalToScreen(convertedLocal) : rawScreen;
        var drawingScreen = controller.AlbumLocalToScreen(
            controller.LastPointerLocal);
        var visualScreen = controller.AlbumLocalToScreen(
            controller.LastVisualPoint);
        var hasStrokePoint = controller.IsDrawing &&
                             controller.HasPointerPoint &&
                             controller.HasVisualPoint;

        PositionMarker(rawMarker, rawScreen, true);
        PositionMarker(convertedMarker, convertedScreen, convertedOk);
        PositionMarker(drawingMarker, drawingScreen, hasStrokePoint);
        PositionMarker(visualMarker, visualScreen, hasStrokePoint);

        var roundTripError = Vector2.Distance(rawScreen, convertedScreen);
        var finalError = hasStrokePoint
            ? Vector2.Distance(rawScreen, visualScreen) : 0f;
        debugText.text =
            $"F8 UGUI TRACE  ACTIVE:{canvasObject.activeInHierarchy} " +
            $"INPUT:{controller.InputEnabled} PHASE:{controller.LastPointerPhase}\n" +
            $"ALBUM rect={RectPoint(albumRoot.rect)} pivot={Point(albumRoot.pivot)} " +
            $"position={Point(albumRoot.position)} anchored={Point(albumRoot.anchoredPosition)} " +
            $"lossyScale={Point(albumRoot.lossyScale)}\n" +
            $"DRAW LAYER rect={RectPoint(playerStrokeLayer.rect)} " +
            $"pivot={Point(playerStrokeLayer.pivot)} " +
            $"position={Point(playerStrokeLayer.position)} " +
            $"anchored={Point(playerStrokeLayer.anchoredPosition)} " +
            $"lossyScale={Point(playerStrokeLayer.lossyScale)}\n" +
            $"CENTER + vertices:{(centerProbe != null ? centerProbe.GeneratedVertexCount : 0)} " +
            $"rectMatch:{DrawingRectMatchesAlbum()}\n" +
            $"screenMouse {Point(controller.LastPolledScreen)}\n" +
            $"albumLocalPoint {Point(controller.LastPolledLocal)}  " +
            $"finalVertex {Point(controller.LastVisualPoint)}\n" +
            $"CONVERTED:{controller.LastPollConverted} " +
            $"INSIDE:{controller.LastPollInside} DRAWING:{controller.IsDrawing}\n" +
            $"STROKES:{controller.StrokeCount} POINTS:{controller.PointCount} " +
            $"MESH VERTICES:{controller.VisualVertexCount}\n" +
            $"Round-trip:{roundTripError:F3}px Final:" +
            (hasStrokePoint ? $"{finalError:F3}px" : "DRAG TO MEASURE");
    }

    private bool DrawingRectMatchesAlbum()
    {
        if (albumRoot == null || playerStrokeLayer == null) return false;
        return Mathf.Abs(albumRoot.rect.width - playerStrokeLayer.rect.width) <=
                   .001f &&
               Mathf.Abs(albumRoot.rect.height - playerStrokeLayer.rect.height) <=
                   .001f &&
               playerStrokeLayer.anchoredPosition.sqrMagnitude <= .000001f &&
               playerStrokeLayer.localScale == Vector3.one &&
               playerStrokeLayer.localRotation == Quaternion.identity &&
               playerStrokeLayer.pivot == albumRoot.pivot;
    }

    private void PositionMarker(RectTransform marker, Vector2 screenPoint,
        bool visible)
    {
        marker.gameObject.SetActive(visible);
        if (!visible) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, screenPoint, null, out var local))
            marker.localPosition = local;
    }

    private static string Point(Vector2 point)
    {
        return $"({point.x:F3}, {point.y:F3})";
    }

    private static string Point(Vector3 point)
    {
        return $"({point.x:F3}, {point.y:F3}, {point.z:F3})";
    }

    private static string RectPoint(Rect rect)
    {
        return $"({rect.x:F2}, {rect.y:F2}, {rect.width:F2}, {rect.height:F2})";
    }

    private static RectTransform CreateStretchRect(string name,
        Transform parent)
    {
        var rect = CreateRect(name, parent, Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static RectTransform CreateRect(string name, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
    {
        var gameObject = new GameObject(name, typeof(RectTransform));
        var rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static RectTransform CreateMarker(string name, Transform parent,
        Color color, float size)
    {
        var marker = CreateRect(name, parent, new Vector2(.5f, .5f),
            new Vector2(.5f, .5f), Vector2.zero, new Vector2(size, size));
        var image = marker.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return marker;
    }

    private static Text CreateText(string name, Transform parent, int size,
        TextAnchor alignment, Color color)
    {
        var gameObject = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Text));
        var text = gameObject.GetComponent<Text>();
        text.rectTransform.SetParent(parent, false);
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

}
