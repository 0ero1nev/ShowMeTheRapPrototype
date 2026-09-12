using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lightweight UGUI polyline. Points are RectTransform-local coordinates;
/// pointer conversion and signature data ownership live in the controller.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class UILineDrawer : MaskableGraphic
{
    [SerializeField, Min(1f)] private float thickness = 4f;
    [SerializeField] private bool drawCenterProbe;

    private readonly List<Vector2> points = new List<Vector2>();

    public IReadOnlyList<Vector2> Points => points;
    public bool HasPoint => points.Count > 0;
    public Vector2 LastPoint => HasPoint ? points[points.Count - 1] : Vector2.zero;
    public int GeneratedVertexCount { get; private set; }

    public void SetThickness(float value)
    {
        thickness = Mathf.Max(1f, value);
        SetVerticesDirty();
    }

    public void SetCenterProbe(bool visible)
    {
        drawCenterProbe = visible;
        SetVerticesDirty();
    }

    public void AddPoint(Vector2 point)
    {
        points.Add(point);
        SetVerticesDirty();
    }

    public void SetPoints(IReadOnlyList<Vector2> source)
    {
        points.Clear();
        if (source != null)
            for (var index = 0; index < source.Count; index++)
                points.Add(source[index]);
        SetVerticesDirty();
    }

    public void ClearPoints()
    {
        points.Clear();
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        GeneratedVertexCount = 0;
        Debug.Log($"UILineDrawer.OnPopulateMesh points.count={points.Count} " +
                  $"rect={rectTransform.rect} centerProbe={drawCenterProbe}");

        var half = thickness * .5f;
        if (drawCenterProbe)
        {
            AddSegment(helper, new Vector2(-100f, 0f),
                new Vector2(100f, 0f), half);
            AddSegment(helper, new Vector2(0f, -100f),
                new Vector2(0f, 100f), half);
        }
        if (points.Count == 0)
        {
            GeneratedVertexCount = helper.currentVertCount;
            return;
        }
        if (points.Count == 1)
        {
            AddQuad(helper,
                points[0] + new Vector2(-half, -half),
                points[0] + new Vector2(-half, half),
                points[0] + new Vector2(half, half),
                points[0] + new Vector2(half, -half));
            GeneratedVertexCount = helper.currentVertCount;
            return;
        }

        for (var index = 1; index < points.Count; index++)
        {
            var start = points[index - 1];
            var end = points[index];
            var delta = end - start;
            if (delta.sqrMagnitude < .000001f) continue;

            AddSegment(helper, start, end, half,
                index == 1, index == points.Count - 1);
        }
        GeneratedVertexCount = helper.currentVertCount;
    }

    private void AddSegment(VertexHelper helper, Vector2 start, Vector2 end,
        float half, bool extendStart = true, bool extendEnd = true)
    {
        var delta = end - start;
        if (delta.sqrMagnitude < .000001f) return;
        var tangent = delta.normalized;
        var normal = new Vector2(-tangent.y, tangent.x) * half;
        if (extendStart) start -= tangent * half;
        if (extendEnd) end += tangent * half;
        AddQuad(helper, start - normal, start + normal,
            end + normal, end - normal);
    }

    private void AddQuad(VertexHelper helper, Vector2 a, Vector2 b,
        Vector2 c, Vector2 d)
    {
        var vertex = UIVertex.simpleVert;
        vertex.color = color;
        vertex.position = a;
        helper.AddVert(vertex);
        vertex.position = b;
        helper.AddVert(vertex);
        vertex.position = c;
        helper.AddVert(vertex);
        vertex.position = d;
        helper.AddVert(vertex);

        var first = helper.currentVertCount - 4;
        helper.AddTriangle(first, first + 1, first + 2);
        helper.AddTriangle(first, first + 2, first + 3);
    }
}
