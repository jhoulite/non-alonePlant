using NUnit.Framework;
using UnityEngine;

namespace Slice
{
    // 構圖以 16:9 確認。比較方的螢幕上下留黑邊，構圖不能被切掉。
    public class FrameTests
    {
        [TestCase(1920, 1080)] [TestCase(2560, 1440)] [TestCase(2340, 1080)] public void SupportedShapesFillTheScreen(float w, float h) => Assert.AreEqual(new Rect(0, 0, 1, 1), Frame.For(w, h));
        [TestCase(2880, 1864)] [TestCase(1024, 768)] public void SquarerScreensKeepTheSixteenByNineView(float w, float h)
        {
            var r = Frame.For(w, h); Assert.AreEqual(16f / 9, r.width * w / (r.height * h), 0.002f); Assert.AreEqual(1, r.width, 1e-4f); Assert.AreEqual(0.5f, r.center.y, 1e-4f);
        }
        [Test] public void VeryWideScreensGetSideBars() { var r = Frame.For(3440, 1200); Assert.AreEqual(19.5f / 9, r.width * 3440 / 1200, 0.002f); Assert.AreEqual(0.5f, r.center.x, 1e-4f); }
    }
}
