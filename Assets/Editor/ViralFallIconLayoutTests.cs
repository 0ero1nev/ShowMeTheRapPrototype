using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class ViralFallIconLayoutTests
{
    [TestCase(1180, 760)]
    [TestCase(1000, 600)]
    [TestCase(1920, 1080)]
    [TestCase(800, 900)]
    [TestCase(2560, 1080)]
    public void FallIconStaysCenteredInEveryCardAtDifferentWindowSizes(
        int width, int height)
    {
        var canvas = CanvasMatrix(width, height);
        for (var slot = 0; slot < 3; slot++)
        {
            var center = new Vector2(380f + slot * 180f, 660f);
            var matrix = IconMatrix(canvas, center);
            var expected = canvas.MultiplyPoint3x4(center);
            var actual = matrix.MultiplyPoint3x4(center);

            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(.001f),
                "The rotated figure must stay at its card's center.");
        }
    }

    [TestCase(1180, 760)]
    [TestCase(1000, 600)]
    [TestCase(1920, 1080)]
    [TestCase(800, 900)]
    [TestCase(2560, 1080)]
    public void FallFigureRemainsInsideItsThumbnailAfterCanvasScaling(
        int width, int height)
    {
        var canvas = CanvasMatrix(width, height);
        var thumbnail = new Rect(640f, 620f, 152f, 46f);
        var size = Mathf.Min(thumbnail.width, thumbnail.height) * .76f;
        var figure = new Rect(thumbnail.center.x - size * .5f,
            thumbnail.center.y - size * .5f, size, size);
        var matrix = IconMatrix(canvas, figure.center);
        var minimum = canvas.MultiplyPoint3x4(thumbnail.min);
        var maximum = canvas.MultiplyPoint3x4(thumbnail.max);
        var screenBounds = Rect.MinMaxRect(minimum.x, minimum.y,
            maximum.x, maximum.y);

        // All head/body/arm/leg rectangles used by DrawViralFallActionIcon
        // fit inside these local bounds. Check the rotated corners as well
        // as the center so the icon cannot drift outside a clipped button.
        foreach (var x in new[] { .20f, .82f })
        foreach (var y in new[] { .08f, .73f })
        {
            var point = new Vector3(figure.x + size * x,
                figure.y + size * y, 0f);
            Assert.IsTrue(screenBounds.Contains(matrix.MultiplyPoint3x4(point)),
                "The falling figure was drawn outside the card thumbnail.");
        }
    }

    [Test]
    public void FallFigureKeepsItsTiltAndScale()
    {
        var canvas = CanvasMatrix(1000, 600);
        var matrix = IconMatrix(canvas, new Vector2(716f, 643f));
        var right = matrix.MultiplyVector(Vector3.right);

        Assert.That(right.magnitude, Is.EqualTo(canvas.m00).Within(.0001f));
        Assert.That(Mathf.Atan2(right.y, right.x) * Mathf.Rad2Deg,
            Is.EqualTo(58f).Within(.0001f));
    }

    private static Matrix4x4 CanvasMatrix(int width, int height)
    {
        var scale = Mathf.Min(width / 1180f, height / 760f);
        return Matrix4x4.TRS(new Vector3((width - 1180f * scale) * .5f,
                (height - 760f * scale) * .5f, 0f),
            Quaternion.identity, new Vector3(scale, scale, 1f));
    }

    private static Matrix4x4 IconMatrix(Matrix4x4 canvas, Vector2 center)
    {
        var method = typeof(ShowMeTheRapDemo).GetMethod("ViralFallIconMatrix",
            BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(method);
        return (Matrix4x4)method.Invoke(null, new object[] { canvas, center });
    }
}
