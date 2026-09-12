using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public sealed class SignatureDrawingControllerTests
{
    private GameObject canvasObject;
    private RectTransform albumRoot;
    private RectTransform strokeLayer;
    private SignatureDrawingController controller;

    [SetUp]
    public void SetUp()
    {
        canvasObject = new GameObject("Test Canvas", typeof(RectTransform),
            typeof(Canvas));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        albumRoot = Rect("AlbumRoot", canvasObject.transform);
        albumRoot.sizeDelta = new Vector2(520f, 520f);
        strokeLayer = Rect("PlayerStrokeLayer", albumRoot);
        strokeLayer.anchorMin = Vector2.zero;
        strokeLayer.anchorMax = Vector2.one;
        strokeLayer.offsetMin = Vector2.zero;
        strokeLayer.offsetMax = Vector2.zero;

        var input = Rect("AllowedArea", albumRoot);
        controller = input.gameObject.AddComponent<SignatureDrawingController>();
        controller.Initialize(albumRoot, strokeLayer, canvas);
    }

    [TearDown]
    public void TearDown()
    {
        if (canvasObject != null) Object.DestroyImmediate(canvasObject);
    }

    [Test]
    public void AlbumLocalPointIsStoredAndDrawnWithoutAnotherTransform()
    {
        controller.StartStroke();
        controller.AddPoint(new Vector2(-260f, -260f));
        controller.AddPoint(new Vector2(120f, 65f));

        var strokes = controller.GetLocalStrokes();

        Assert.AreEqual(1, strokes.Count);
        Assert.AreEqual(new Vector2(-260f, -260f), strokes[0][0]);
        Assert.AreEqual(new Vector2(120f, 65f), strokes[0][1]);
        Assert.AreEqual(new Vector2(120f, 65f),
            controller.LastVisualPoint);
        Assert.AreEqual(0f, controller.PointerVisualDistance, .0001f);
    }

    [Test]
    public void EachStrokeOwnsASeparateVisualAndClearRemovesEverything()
    {
        controller.StartStroke();
        controller.AddPoint(new Vector2(-80f, 40f));
        controller.EndStroke();
        controller.StartStroke();
        controller.AddPoint(new Vector2(90f, -30f));
        controller.EndStroke();

        Assert.AreEqual(2, controller.GetLocalStrokes().Count);
        Assert.AreEqual(2, strokeLayer.childCount);

        controller.Clear();

        Assert.AreEqual(0, controller.GetLocalStrokes().Count);
        Assert.AreEqual(0, strokeLayer.childCount);
    }

    [Test]
    public void OneStrokeModeRejectsASecondStroke()
    {
        controller.SetOneStrokeOnly(true);
        controller.StartStroke();
        controller.AddPoint(Vector2.zero);
        controller.EndStroke();
        controller.StartStroke();
        controller.AddPoint(new Vector2(50f, 50f));

        Assert.AreEqual(1, controller.GetLocalStrokes().Count);
        Assert.AreEqual(1, strokeLayer.childCount);
        Assert.IsFalse(controller.IsDrawing);
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var gameObject = new GameObject(name, typeof(RectTransform));
        var rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        return rect;
    }
}
