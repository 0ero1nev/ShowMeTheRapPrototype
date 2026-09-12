using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Owns the minimal realtime path: screen mouse -> AlbumRoot local point ->
/// UILineDrawer vertex. Persistence and normalized restore are intentionally
/// disabled until this path has been verified at all five AlbumRect anchors.
/// </summary>
public sealed class SignatureDrawingController : MonoBehaviour,
    IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [SerializeField] private RectTransform albumRoot;
    [SerializeField] private RectTransform playerStrokeLayer;
    [SerializeField] private Canvas drawingCanvas;
    [SerializeField] private Color lineColor = Color.black;
    [SerializeField, Min(1f)] private float lineThickness = 4f;
    [SerializeField] private bool inputEnabled = true;

    private readonly List<List<Vector2>> localStrokes =
        new List<List<Vector2>>();
    private readonly List<UILineDrawer> visualStrokes =
        new List<UILineDrawer>();

    private List<Vector2> activeStroke;
    private UILineDrawer activeVisual;
    private Camera pointerCamera;
    private bool drawing;
    private bool oneStrokeOnly;
    private bool oneStrokeCompleted;
    private Vector2 lastPointerLocal;
    private Vector2 lastVisualPoint;
    private bool hasVisualPoint;
    private bool strokeEndedPending;
    private bool deferPointerSampling;
    private bool pendingPointerSample;
    private bool pendingPointerUp;
    private Vector2 pendingScreenPoint;
    private bool centerSampleLogged;

    public bool IsDrawing => drawing;
    public bool InputEnabled => inputEnabled;
    public int Revision { get; private set; }
    public int StrokeCount => localStrokes.Count;
    public int PointCount
    {
        get
        {
            var count = 0;
            for (var index = 0; index < localStrokes.Count; index++)
                count += localStrokes[index]?.Count ?? 0;
            return count;
        }
    }
    public int VisualVertexCount
    {
        get
        {
            var count = 0;
            for (var index = 0; index < visualStrokes.Count; index++)
                if (visualStrokes[index] != null)
                    count += visualStrokes[index].GeneratedVertexCount;
            return count;
        }
    }
    public Vector2 LastPolledScreen { get; private set; }
    public Vector2 LastPolledLocal { get; private set; }
    public bool LastPollConverted { get; private set; }
    public bool LastPollInside { get; private set; }
    public string LastPointerPhase { get; private set; } = "NONE";
    public bool HasPointerPoint { get; private set; }
    public Vector2 LastPointerLocal => lastPointerLocal;
    public bool HasVisualPoint => hasVisualPoint;
    public Vector2 LastVisualPoint => lastVisualPoint;
    public Vector3 AlbumPosition => albumRoot != null
        ? albumRoot.position : Vector3.zero;
    public Vector2 AlbumAnchoredPosition => albumRoot != null
        ? albumRoot.anchoredPosition : Vector2.zero;
    public Rect AlbumRect => albumRoot != null ? albumRoot.rect : default;
    public float PointerVisualDistance => HasPointerPoint && HasVisualPoint
        ? Vector2.Distance(lastPointerLocal, LastVisualPoint) : 0f;

    public void Initialize(RectTransform root, RectTransform strokeLayer,
        Canvas canvas)
    {
        albumRoot = root;
        playerStrokeLayer = strokeLayer;
        drawingCanvas = canvas;
    }

    public void SetInputEnabled(bool enabled)
    {
        inputEnabled = enabled;
        if (!inputEnabled && drawing) EndStroke();
    }

    public void SetOneStrokeOnly(bool enabled)
    {
        oneStrokeOnly = enabled;
    }

    public void SetVisualStyle(Color color, float thickness)
    {
        lineColor = color;
        lineThickness = Mathf.Max(1f, thickness);
    }

    public void SetDeferredPointerSampling(bool deferred)
    {
        deferPointerSampling = deferred;
    }

    public void StartStroke()
    {
        if (!inputEnabled || drawing ||
            (oneStrokeOnly && oneStrokeCompleted) ||
            albumRoot == null || playerStrokeLayer == null) return;

        activeStroke = new List<Vector2>();
        localStrokes.Add(activeStroke);
        activeVisual = CreateVisualStroke(visualStrokes.Count);
        visualStrokes.Add(activeVisual);
        drawing = true;
        Revision++;
    }

    public void AddPoint(Vector2 albumLocalPoint)
    {
        if (!drawing || activeStroke == null || activeVisual == null ||
            albumRoot == null) return;

        // ScreenPointToLocalPointInRectangle already returned AlbumRoot local
        // space. Store and draw that point verbatim; do not subtract a parent
        // origin or apply any scale/offset here.
        var visualPoint = albumLocalPoint;

        // OnGUI may call the polling bridge more than once per frame.
        // Ignore only an exactly unchanged point; this is not distance-based
        // sampling, and the live endpoint still remains at the pointer.
        if (activeStroke.Count > 0 &&
            (activeStroke[activeStroke.Count - 1] - albumLocalPoint).sqrMagnitude <
            .0000000001f)
        {
            lastPointerLocal = visualPoint;
            lastVisualPoint = visualPoint;
            HasPointerPoint = true;
            hasVisualPoint = true;
            return;
        }

        // Phase one deliberately has no smoothing, resampling or minimum
        // distance. The visual endpoint is updated on every pointer sample.
        activeStroke.Add(albumLocalPoint);
        activeVisual.AddPoint(visualPoint);
        lastPointerLocal = visualPoint;
        lastVisualPoint = activeVisual.LastPoint;
        hasVisualPoint = true;
        HasPointerPoint = true;
        Revision++;
    }

    public void EndStroke()
    {
        if (!drawing) return;
        drawing = false;
        var completed = activeStroke != null && activeStroke.Count > 0;
        oneStrokeCompleted = oneStrokeCompleted || completed;
        strokeEndedPending = strokeEndedPending || completed;
        activeStroke = null;
        activeVisual = null;
        Revision++;
    }

    public void Clear()
    {
        drawing = false;
        activeStroke = null;
        activeVisual = null;
        oneStrokeCompleted = false;
        HasPointerPoint = false;
        hasVisualPoint = false;
        strokeEndedPending = false;
        pendingPointerSample = false;
        pendingPointerUp = false;
        centerSampleLogged = false;
        localStrokes.Clear();
        for (var index = visualStrokes.Count - 1; index >= 0; index--)
            if (visualStrokes[index] != null)
            {
                visualStrokes[index].gameObject.SetActive(false);
                if (Application.isPlaying)
                    Destroy(visualStrokes[index].gameObject);
                else
                    DestroyImmediate(visualStrokes[index].gameObject);
            }
        visualStrokes.Clear();
        Revision++;
    }

    public bool ConsumeStrokeEnded()
    {
        var ended = strokeEndedPending;
        strokeEndedPending = false;
        return ended;
    }

    public List<List<Vector2>> GetLocalStrokes()
    {
        var copy = new List<List<Vector2>>(localStrokes.Count);
        for (var index = 0; index < localStrokes.Count; index++)
            copy.Add(new List<Vector2>(localStrokes[index]));
        return copy;
    }

    public bool TryScreenToAlbumLocal(Vector2 screenPoint,
        Camera eventCamera, out Vector2 localPoint)
    {
        localPoint = Vector2.zero;
        if (albumRoot == null) return false;
        var camera = drawingCanvas != null &&
                     drawingCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null : eventCamera != null ? eventCamera :
                drawingCanvas != null ? drawingCanvas.worldCamera : null;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            albumRoot, screenPoint, camera, out localPoint);
    }

    public Vector2 AlbumLocalToScreen(Vector2 localPoint)
    {
        if (albumRoot == null) return Vector2.zero;
        var camera = drawingCanvas != null &&
                     drawingCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null : drawingCanvas != null ? drawingCanvas.worldCamera : null;
        return RectTransformUtility.WorldToScreenPoint(camera,
            albumRoot.TransformPoint(localPoint));
    }

    public void RefreshLivePointer()
    {
        if (!drawing || !inputEnabled) return;
        var screenPoint = pendingPointerSample
            ? pendingScreenPoint : (Vector2)Input.mousePosition;
        if (pendingPointerSample || Input.GetMouseButton(0) ||
            pendingPointerUp)
            AddScreenPoint(screenPoint, pointerCamera);
        pendingPointerSample = false;
        if (!pendingPointerUp) return;
        pendingPointerUp = false;
        EndStroke();
    }

    /// <summary>
    /// Authoritative input path used by the record-store overlay. It is called
    /// only after AlbumRoot has been placed for the current frame, so it does
    /// not depend on a dynamically-created EventSystem receiving PointerDown.
    /// </summary>
    public void PollMouseInput(bool eventDown, bool eventHeld, bool eventUp)
    {
        if (!inputEnabled || albumRoot == null) return;
        var down = Input.GetMouseButtonDown(0) || eventDown;
        var held = Input.GetMouseButton(0) || eventHeld || down;
        var up = Input.GetMouseButtonUp(0) || eventUp;
        var screenPoint = (Vector2)Input.mousePosition;
        LastPolledScreen = screenPoint;
        LastPointerPhase = down ? "DOWN" : up ? "UP" : held ? "HELD" : "IDLE";
        LastPollConverted = TryScreenToAlbumLocal(screenPoint, null,
            out var polledLocal);
        LastPolledLocal = polledLocal;
        LastPollInside = LastPollConverted &&
                         albumRoot.rect.Contains(polledLocal);

        if (down && LastPollInside)
            StartStroke();

        if (drawing && (down || held || up) && LastPollConverted)
            AddPoint(polledLocal);

        if (drawing && LastPollInside && polledLocal.sqrMagnitude <= 64f &&
            !centerSampleLogged)
        {
            centerSampleLogged = true;
            Debug.Log("SIGNATURE LOCAL CENTER TEST\n" +
                      $"screenMouse={screenPoint}\n" +
                      $"albumRect.position={albumRoot.position}\n" +
                      $"albumRect.anchoredPosition={albumRoot.anchoredPosition}\n" +
                      $"albumRect.rect={albumRoot.rect}\n" +
                      $"albumLocalPoint={polledLocal}\n" +
                      $"finalVertex={LastVisualPoint}\n" +
                      $"vertexDelta={Vector2.Distance(polledLocal, LastVisualPoint):F4}px");
        }
        else if (polledLocal.sqrMagnitude > 400f)
        {
            centerSampleLogged = false;
        }

        if (drawing && up) EndStroke();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        pointerCamera = eventData.pressEventCamera;
        StartStroke();
        HandleScreenPoint(eventData.position, pointerCamera);
        eventData.Use();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!drawing) return;
        HandleScreenPoint(eventData.position, eventData.pressEventCamera);
        eventData.Use();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left ||
            !drawing) return;
        HandleScreenPoint(eventData.position, eventData.pressEventCamera);
        if (deferPointerSampling)
            pendingPointerUp = true;
        else
            EndStroke();
        eventData.Use();
    }

    private void Update()
    {
        if (!drawing) return;
        if (deferPointerSampling)
        {
            pendingScreenPoint = Input.mousePosition;
            pendingPointerSample = true;
            if (!Input.GetMouseButton(0)) pendingPointerUp = true;
            return;
        }
        if (!Input.GetMouseButton(0))
        {
            EndStroke();
            return;
        }

        // Reconvert every frame. This also remains correct if AlbumRoot moves
        // or rotates while the physical pointer itself is stationary.
        AddScreenPoint(Input.mousePosition, pointerCamera);
    }

    private void HandleScreenPoint(Vector2 screenPoint, Camera eventCamera)
    {
        pointerCamera = eventCamera;
        if (!deferPointerSampling)
        {
            AddScreenPoint(screenPoint, eventCamera);
            return;
        }
        pendingScreenPoint = screenPoint;
        pendingPointerSample = true;
    }

    private void AddScreenPoint(Vector2 screenPoint, Camera eventCamera)
    {
        if (TryScreenToAlbumLocal(screenPoint, eventCamera,
                out var localPoint))
            AddPoint(localPoint);
    }

    private UILineDrawer CreateVisualStroke(int index)
    {
        var stroke = new GameObject($"Stroke_{index}",
            typeof(RectTransform), typeof(CanvasRenderer),
            typeof(UILineDrawer));
        var rect = stroke.GetComponent<RectTransform>();
        rect.SetParent(playerStrokeLayer, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = albumRoot != null
            ? albumRoot.pivot : new Vector2(.5f, .5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one;
        rect.SetAsLastSibling();
        var drawer = stroke.GetComponent<UILineDrawer>();
        drawer.enabled = true;
        drawer.raycastTarget = false;
        drawer.color = lineColor;
        drawer.canvasRenderer.SetAlpha(1f);
        drawer.SetThickness(lineThickness);
        return drawer;
    }
}
