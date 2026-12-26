using System.Linq;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Slice
{
    // 玩家抽牌時點擊的範圍。停在原處再點一次，一定要還是同一張。
    public class FanTests
    {
        Camera cam; CardFan fan; Vector3 hand; GameObject root;

        [SetUp] public void Up()
        {
            var layout = JObject.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Slice/greybox_layout.json").text); root = new GameObject("FanTestCam"); cam = root.AddComponent<Camera>(); cam.fieldOfView = 18.6f; cam.aspect = 16f / 9; cam.transform.SetPositionAndRotation(new Vector3(0, 5, -9), Quaternion.Euler(31, -7.6f, 0)); hand = cam.ViewportToWorldPoint(new Vector3(0.28f, 0.6f, 10)); fan = new CardFan("test", layout["scene"]["fans"], AssetDatabase.LoadAssetAtPath<Material>("Assets/_Slice/Materials/CardBack.mat"), JObject.Parse("{\"allH\":0.4,\"pickH\":0.8}"));
        }
        [TearDown] public void Down() { Object.DestroyImmediate(root); Object.DestroyImmediate(GameObject.Find("Fan_test")); }

        void Settle(int raised) { fan.Open = 1; fan.Raised = raised; for (int i = 0; i < 90; i++) fan.Tick(cam, hand, 1 / 30f); }
        static Vector2[] Grid() => (from x in Enumerable.Range(0, 90) from y in Enumerable.Range(0, 60) select new Vector2(0.10f + x * 0.004f, 0.48f + y * 0.004f)).ToArray();

        [TestCase(1)] [TestCase(2)] [TestCase(6)] [TestCase(8)] public void ClickingTheSameSpotAgainStaysOnTheRaisedCard(int n)
        {
            fan.SetCount(n); Settle(-1); var hits = Grid().Select(p => (p, i: fan.HitTest(cam, p))).Where(h => h.i >= 0).ToArray(); Assert.Greater(hits.Length, 40);
            for (int i = 0; i < n; i++) { Settle(i); var lost = hits.Count(h => h.i == i && fan.HitTest(cam, h.p) != i); Assert.AreEqual(0, lost, $"{n} cards, card {i}: {lost} of {hits.Count(h => h.i == i)} points lost"); }
        }
        [Test] public void OtherCardsCanStillBeReachedWhileOneIsRaised()
        {
            fan.SetCount(8); Settle(-1); var hits = Grid().Select(p => (p, i: fan.HitTest(cam, p))).Where(h => h.i >= 0).ToArray();
            for (int i = 0; i < 8; i++) { Settle(i); for (int j = 0; j < 8; j++) { if (j == i) continue; int all = hits.Count(h => h.i == j), kept = hits.Count(h => h.i == j && fan.HitTest(cam, h.p) == j); Assert.Greater(kept, all * 0.7f, $"raised {i}, card {j}"); } }
        }
        [Test] public void WhileHoldingYouHaveToLeaveByTwoPercentToCancel()
        {
            fan.SetCount(6); Settle(-1); var q = fan.Card(0); Vector2 Left(float h) { var edge = (Vector2)cam.WorldToViewportPoint(q.TransformPoint(new Vector3(-0.5f, 0, 0))); return edge - new Vector2(h / 100 / cam.aspect, 0); }      // 離最左邊那張的邊 h（畫面高的 %）
            Assert.AreEqual(0, fan.HitTest(cam, Left(1.2f), 2)); Assert.AreEqual(-1, fan.HitTest(cam, Left(1.2f)), "without holding only the card itself counts"); Assert.AreEqual(-1, fan.HitTest(cam, Left(3.2f), 2));
        }
        [Test] public void TheHandCoversTheEdgeJustLikeItCoversTheCard() { fan.SetCount(3); fan.Edge = true; Settle(-1); foreach (var r in fan.Card(1).GetComponentsInChildren<Renderer>()) Assert.AreEqual("Slice/CardBack", r.sharedMaterial.shader.name, r.name); Assert.AreEqual(2, fan.Card(1).GetComponentsInChildren<Renderer>().Length); }      // 這個材質會讓開手的位置
        [Test] public void TheEdgeGrowsInAndTheBoxIgnoresWhatIsRaised() { fan.SetCount(5); Settle(-1); var box = fan.Box; fan.Edge = true; fan.Tick(cam, hand, 0.05f); float early = fan.Card(0).GetChild(0).localScale.x; Settle(2); Assert.Greater(fan.Card(0).GetChild(0).localScale.x, early); Assert.AreEqual(box.xMax, fan.Box.xMax, 0.01f); Assert.AreEqual(box.yMax, fan.Box.yMax, 0.01f); Assert.Greater(box.width, box.height * 0.8f); }
        [Test] public void EveryCardGetsTheSameEdgeAndOnlyThePickedOneIsWider() { fan.SetCount(5); fan.Edge = true; Settle(3); Assert.IsTrue(fan.EdgeOn); for (int i = 0; i < 5; i++) Assert.AreEqual(i == 3 ? 0.8f : 0.4f, fan.EdgeWidth(i), 0.01f); fan.Edge = false; Settle(-1); Assert.IsFalse(fan.EdgeOn); }
        [Test] public void TheRaisedTopIsClickableToo() { fan.SetCount(6); Settle(2); var q = fan.Card(2); Assert.AreEqual(2, fan.HitTest(cam, (Vector2)cam.WorldToViewportPoint(q.TransformPoint(new Vector3(0, 0.45f, 0))))); }
    }
}
