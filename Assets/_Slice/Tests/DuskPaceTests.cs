using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Slice
{
    // 天色一拍一拍往夜晚走。拍 2～4 走得慢，玩家才來得及看到影子變長（美術 2026-12-27）；牌局和收尾維持第五版的速度
    public class DuskPaceTests
    {
        static JObject Flow() => JObject.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Slice/Config/slice_flow.json").text);
        static float SecondsToSettle(DuskPace p, int beat) { p.Go(beat); float t = 0; while (p.Dark < p.Target && t < 60) { p.Tick(0.02f); t += 0.02f; } return t; }

        [Test] public void DuskMovesSlowlyEnoughToWatchUntilCooking()
        {
            var p = new DuskPace(Flow()["light"]); p.Jump(0); Assert.AreEqual(4.8f, SecondsToSettle(p, 2), 0.1f); Assert.AreEqual(7.2f, SecondsToSettle(p, 3), 0.1f); Assert.AreEqual(10, SecondsToSettle(p, 4), 0.1f);
        }
        [Test] public void CardsAndFarewellKeepTheirPace() { var p = new DuskPace(Flow()["light"]); p.Jump(0.55f); Assert.AreEqual(4.8f, SecondsToSettle(p, 5), 0.1f); Assert.AreEqual(0.6f, SecondsToSettle(p, 6), 0.1f); }
        [Test] public void JumpingLandsAtOnceAndStays() { var p = new DuskPace(Flow()["light"]); p.Go(4); p.Jump(0.12f); p.Tick(1); Assert.AreEqual(0.12f, p.Dark, 1e-6f); }

        // 一路快跳過來：天色還沒走完就到牌局，影子最多再 7 秒就要消失
        [Test] public void LongShadowIsGoneSoonAfterSkippingToCards()
        {
            var f = Flow(); var p = new DuskPace(f["light"]); var s = new SunShadow(f["longShadow"]); p.Jump(0); p.Go(5); float t = 0; do { p.Tick(0.02f); s.Tick(p.Dark, false, 0.02f); t += 0.02f; } while (s.Kept > 0 && t < 60); Assert.LessOrEqual(t, 7);
        }
    }
}
