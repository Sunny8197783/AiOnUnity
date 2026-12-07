// Screen canvases on any aspect ratio: the canvas is never smaller than 1920 x 1080 (CanvasScaler Expand), and a
// UiScreen window bigger than the canvas is scaled down as a whole instead of being clipped.
using AiOn.UI;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    public class SweepFix9Tests
    {
        [Test]
        public void CanvasSize_IsNeverSmallerThanTheReference()
        {
            foreach (var px in new[] { new Vector2(1920, 1080), new Vector2(1600, 1200), new Vector2(1280, 1024), new Vector2(2560, 1080), new Vector2(3440, 1440), new Vector2(1280, 800) })
            {
                var c = UiKit.CanvasSize(px.x, px.y);
                Assert.That(c.x, Is.GreaterThanOrEqualTo(1920f - 0.01f), $"{px} width");
                Assert.That(c.y, Is.GreaterThanOrEqualTo(1080f - 0.01f), $"{px} height");
                Assert.That(c.x / c.y, Is.EqualTo(px.x / px.y).Within(1e-3f), $"{px} keeps the screen's shape");
            }
            Assert.That(UiKit.CanvasSize(3840, 2160), Is.EqualTo(new Vector2(1920, 1080)));
            Assert.That(UiKit.CanvasSize(0, 0), Is.EqualTo(new Vector2(1920, 1080)), "a zero-size screen does not divide by zero");
            Assert.That(UiKit.CanvasSize(float.NaN, 1080), Is.EqualTo(new Vector2(1920, 1080)));
        }

        [Test]
        public void WindowFit_ShrinksOnlyAWindowThatDoesNotFit()
        {
            Assert.That(UiScreen.WindowFit(1920, 1080, 1720, 940), Is.EqualTo(1f));
            Assert.That(UiScreen.WindowFit(1662, 1247, 1760, 1000), Is.EqualTo((1662f - 32f) / 1760f).Within(1e-5f), "too wide: scaled to the width");
            Assert.That(UiScreen.WindowFit(2217, 935, 1320, 1010), Is.EqualTo((935f - 32f) / 1010f).Within(1e-5f), "too tall: scaled to the height");
            Assert.That(UiScreen.WindowFit(0, 0, 1720, 940), Is.EqualTo(1f));
            Assert.That(UiScreen.WindowFit(1920, 1080, 0, 0), Is.EqualTo(1f), "an empty window is left alone");
            Assert.That(UiScreen.WindowFit(100, 100, 1720, 940), Is.EqualTo(0.5f), "never unreadably small");
            Assert.That(UiScreen.WindowFit(float.NaN, 1080, 1720, 940), Is.EqualTo(1f));
        }
    }
}
