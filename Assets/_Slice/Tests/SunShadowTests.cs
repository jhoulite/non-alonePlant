using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Slice
{
    // 太陽的長影子（第六版）：平常越晚越長，再淡掉；減少動態時長度不變，只淡入淡出；可以整個關掉
    public class SunShadowTests
    {
        const float Frame = 1 / 60f;
        static JToken Cfg() => JObject.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Slice/Config/slice_flow.json").text)["longShadow"];
        static SunShadow New(bool reduce, float dark = 0) { var s = new SunShadow(Cfg()); s.Tick(dark, reduce, 0); return s; }

        [Test] public void StartsShortAndGrowsLongAsTheSunSets()
        {
            var s = New(false); Assert.AreEqual(1.2f, s.LengthM, 1e-4f); Assert.AreEqual(1, s.Kept, 1e-4f); float last = s.LengthM;
            for (float d = 0; d <= 0.5f; d += 0.01f) { s.Tick(d, false, Frame); Assert.GreaterOrEqual(s.LengthM, last); last = s.LengthM; }
            s.Tick(0.5f, false, Frame); Assert.AreEqual(3.2f, s.LengthM, 1e-3f);
        }

        [Test] public void FadesOutBeforeNightAndNeverComesBack()
        {
            var s = New(false); float last = 1; for (float d = 0; d <= 1; d += 0.01f) { s.Tick(d, false, Frame); Assert.LessOrEqual(s.Kept, last); last = s.Kept; }
            s.Tick(0.38f, false, Frame); Assert.AreEqual(1, s.Kept, 1e-4f); foreach (float d in new[] { 0.575f, 0.8f, 1 }) { s.Tick(d, false, Frame); Assert.AreEqual(0, s.Kept, 1e-6f); }
        }

        [Test] public void ReducedMotionKeepsOneLengthAndOnlyFades()
        {
            var s = New(true); float length = s.LengthM, last = 1; Assert.AreEqual(1, s.Kept, 1e-4f);
            for (float d = 0; d <= 1; d += 0.005f) { s.Tick(d, true, Frame); Assert.AreEqual(length, s.LengthM); Assert.LessOrEqual(s.Kept, last); last = s.Kept; }
            Assert.AreEqual(0, last, 1e-6f);
        }

        // 玩到一半才切換：影子先淡掉，看不見的時候才換長度，再淡回來
        [TestCase(true)] [TestCase(false)] public void SwitchingMidwayChangesLengthOnlyWhileInvisible(bool to)
        {
            var s = New(!to, 0.35f); float from = s.LengthM; bool changed = false;
            for (int i = 0; i < 120; i++) { float before = s.LengthM; s.Tick(0.35f, to, Frame); if (s.LengthM != before) { changed = true; Assert.AreEqual(0, s.Kept, 1e-6f); } }
            Assert.IsTrue(changed); Assert.AreNotEqual(from, s.LengthM); Assert.AreEqual(1, s.Kept, 1e-4f);
        }

        [Test] public void CanBeTurnedOffForPhones() { var c = Cfg(); c["on"] = false; var s = new SunShadow(c); s.Tick(0, false, 0); Assert.AreEqual(0, s.Kept); s.Tick(0.3f, true, Frame); Assert.AreEqual(0, s.Kept); }
        [Test] public void IsOnInTheDesktopBuild() => Assert.IsTrue(new SunShadow(Cfg()).On);
    }
}
