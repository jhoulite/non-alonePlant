using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Slice
{
    // 玩家自己的手牌。整個切片只有這裡看得到牌面，所以不發出任何聲音、鏡頭或角色動作。
    public sealed class PlayerHandView
    {
        public static readonly string[] Faces = { "1_tomato", "2_chili", "3_pot", "4_firewood", "5_spoon", "6_fish", "7_mushroom", "8_tent", "9_blanket" };
        public static string Face(int card) => card == CardGame.Ghost ? "joker" : Faces[CardGame.Kind(card)];
        sealed class Item { public int Card; public RectTransform Rt; public Image Edge; public Vector2 Base, At; public float Deg, Lift, EdgeW; public bool Fresh; }      // Base：沒抬起時的位置，點擊用這個判定

        readonly Ui ui; readonly JToken cfg, raise, edge; readonly RectTransform layer; readonly List<Item> items = new List<Item>(); float up; public bool MyTurn; public bool Visible = true; float shown;
        // Raised：別人正要抽走的那張；Lifted：玩家自己抬高的；Cursor：手指按著或方向鍵選到的；Edge：牌要從這裡被抽走
        public int Raised = -1, Lifted = -1, Cursor = -1; public bool Edge; float edgeA, waveT = -1, topNow; int nudge = -1; float nudgeT;
        public PlayerHandView(Ui ui, JToken cfg, JToken raise, JToken edge) { this.ui = ui; this.cfg = cfg; this.raise = raise; this.edge = edge; layer = new GameObject("Hand", typeof(RectTransform)).GetComponent<RectTransform>(); layer.SetParent(ui.Root, false); layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one; layer.sizeDelta = Vector2.zero; layer.SetSiblingIndex(1); }
        public int Count => items.Count; public int CardAt(int i) => items[i].Card;

        public void Set(IReadOnlyList<int> cards) { foreach (var i in items) Kill(i); items.Clear(); Raised = Lifted = Cursor = nudge = -1; waveT = -1; foreach (int c in cards) Add(c); }
        static void Kill(Item i) { Object.Destroy(i.Rt.gameObject); Object.Destroy(i.Edge.gameObject); }
        public void Nudge(int i) { nudge = i; nudgeT = 0; }                                  // 鎖定後點牌：輕輕抬一下就放回
        public void Wave() => waveT = 0; public bool Waving => waveT >= 0;                    // 從左到右每張輪流抬一次，不停在任何一張
        public float LiftOf(int i) => items[i].Lift; public bool EdgeOn => edgeA > 0.5f; public float EdgeWidth(int i) => items[i].EdgeW;
        public Vector2 TopCenter(float aboveH) => new Vector2(0.5f, 1 - (topNow - aboveH) / 100);      // 手牌上緣中央（畫面 0–1，左下起算），整排升起時跟著移
        public void Add(int card)
        {
            bool ghost = card == CardGame.Ghost; float w = cfg["card"].F("widthH"), h = cfg["card"].F("heightH"); var rt = ui.Img(layer, "Card", ghost ? "card_face_joker" : "card_face", Color.white, w, h); var ic = cfg["faceIcon"]; float s = ic.F("sizeH");
            var icon = ui.Img(rt, "Icon", "face_" + Face(card), Color.white, s, s); icon.anchorMin = icon.anchorMax = new Vector2(0, 1); icon.anchoredPosition = new Vector2(ic.F("centerFromLeftH"), -ic.F("centerFromTopH")) * Ui.U; items.Add(new Item { Card = card, Rt = rt, Edge = ui.Rounded(layer, "Edge", 1.3f), Fresh = true });
        }
        // 成對的那兩張排到最左邊、靠在一起，和其他牌留一點空隙，輕輕起伏（減少動態時不動，牌的外圍亮一圈）
        public int PairKind = -1; const float PairGapH = 4; static readonly Color Warm = new Color(1, 0.62f, 0.22f), Cream = new Color32(0xFA, 0xF2, 0xE0, 0xFF); RawImage[] glow; float glowA;
        public void Gather(int kind) { var two = items.Where(i => i.Card != CardGame.Ghost && CardGame.Kind(i.Card) == kind).ToArray(); items.RemoveAll(i => two.Contains(i)); items.InsertRange(0, two); PairKind = kind; }
        public bool InPair(int i) => PairKind >= 0 && i < 2;
        public Vector2 VisiblePoint(int i) { float w = cfg["card"].F("widthH"), step = cfg.F("revealWidthH"); return ViewPos(i) - new Vector2(i == items.Count - 1 ? 0 : (w - step) / 2 / 100 / ui.Aspect, 0); }      // 沒被右邊那張蓋住的地方
        public int HitTest(Vector2 view, float margin = 0)      // 右邊的牌壓在左邊上面。用沒抬起時的位置判定；margin：按住滑動時，離外緣多遠才算滑開（H）
        {
            var p = new Vector2((view.x - 0.5f) * 100 * ui.Aspect, (1 - view.y) * 100); float w = cfg["card"].F("widthH"), h = cfg["card"].F("heightH");
            bool In(int k, Vector2 at, float m) { var d = p - at; d.y = -d.y; d = Quaternion.Euler(0, 0, -items[k].Deg) * d; return Mathf.Abs(d.x) <= w / 2 + m && Mathf.Abs(d.y) <= h / 2 + m; }
            int hit = -1; for (int k = items.Count - 1; k >= 0 && hit < 0; k--) if (In(k, items[k].Base, 0)) hit = k; if (Lifted >= 0 && Lifted < items.Count && hit < Lifted && In(Lifted, items[Lifted].At, 0)) return Lifted;      // 抬起後露出來的部分也算
            for (int k = items.Count - 1; k >= 0 && hit < 0 && margin > 0; k--) if (In(k, items[k].Base, margin)) hit = k; return hit;
        }
        public void RemoveAt(int i) { Kill(items[i]); items.RemoveAt(i); Raised = Lifted = Cursor = nudge = -1; }
        public int IndexOfKind(int kind) => items.FindIndex(i => CardGame.Kind(i.Card) == kind && i.Card != CardGame.Ghost);
        public Vector2 ViewPos(int i) => new Vector2(0.5f + items[i].At.x / 100 / ui.Aspect, 1 - items[i].At.y / 100);

        public void Tick(float dt)
        {
            up = Mathf.Lerp(up, MyTurn ? cfg.F("onTurnShiftUpH") : 0, Ease.Follow(7, dt)); shown = Mathf.MoveTowards(shown, Visible ? 1 : 0, dt * 4); float top = cfg["restEdges"].F("topH") - up + (1 - Ease.Smooth(shown)) * 30, step = cfg.F("revealWidthH"), h = cfg["card"].F("heightH"), deg = cfg["fan"].F("perCardDeg"), drop = cfg["fan"].F("outerDropMaxH"), mid = (items.Count - 1) / 2f;
            if (glow == null) glow = Enumerable.Range(0, 2).Select(n => ui.Img(layer, "PairGlow", "card_face", Color.clear, cfg["card"].F("widthH") + 2.4f, h + 2.4f).GetComponent<RawImage>()).ToArray(); glowA = Mathf.MoveTowards(glowA, PairKind >= 0 && Motion.Reduce ? 1 : 0, dt * 5); for (int n = 0; n < 2; n++) { glow[n].transform.SetSiblingIndex(n); glow[n].color = new Color(Warm.r, Warm.g, Warm.b, glowA); }
            topNow = top; edgeA = Mathf.MoveTowards(edgeA, Edge ? 1 : 0, dt / 0.3f); if (nudge >= 0 && (nudgeT += dt) > 0.3f) nudge = -1; if (waveT >= 0 && (waveT += dt) > (Motion.Reduce ? 1.2f : (items.Count - 1) * raise.F("waveStepSec") + raise.F("waveEachSec"))) waveT = -1;
            for (int k = 0; k < items.Count; k++)
            {
                var i = items[k]; float t = k - mid; bool pair = InPair(k); var to = new Vector2(t * step + (PairKind < 0 ? 0 : pair ? -PairGapH / 2 : PairGapH / 2), top + h / 2 + drop * (t / 3) * (t / 3) - (pair && !Motion.Reduce ? 1.1f * (1 + Mathf.Sin((float)SliceClock.Now * 3.2f)) : 0)); if (i.Fresh) { i.Base = to + new Vector2(0, 9); i.Fresh = false; } i.Base = Vector2.Lerp(i.Base, to, Ease.Follow(9, dt));
                float want = Mathf.Max(k == Lifted ? raise.F("liftH") : 0, k == Raised ? 3.5f : 0, k == Cursor || pair && InPair(Cursor) ? raise.F("pressH") * (pair ? 2 : 1) : 0); if (k == Lifted && k == Cursor) want += raise.F("pressH") * 0.5f; if (k == nudge) want += raise.F("nudgeH") * Mathf.Sin(Mathf.Clamp01(nudgeT / 0.3f) * Mathf.PI); if (waveT >= 0 && !Motion.Reduce) want += raise.F("waveH") * Mathf.Sin(Mathf.Clamp01((waveT - k * raise.F("waveStepSec")) / raise.F("waveEachSec")) * Mathf.PI);
                i.Lift = Mathf.Lerp(i.Lift, want, Ease.Follow(14, dt)); i.At = i.Base - new Vector2(0, i.Lift); i.Deg = Mathf.Lerp(i.Deg, -t * deg, Ease.Follow(9, dt));
                if (pair && glow != null) { var r = glow[k].rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 1); r.anchoredPosition = new Vector2(i.At.x, -i.At.y) * Ui.U; r.localRotation = Quaternion.Euler(0, 0, i.Deg); }
                i.Rt.anchorMin = i.Rt.anchorMax = new Vector2(0.5f, 1); i.Rt.anchoredPosition = new Vector2(i.At.x, -i.At.y) * Ui.U; i.Rt.localRotation = Quaternion.Euler(0, 0, i.Deg); 
                float glowUp = waveT >= 0 && Motion.Reduce ? Mathf.Sin(Mathf.Clamp01(waveT / 1.2f) * Mathf.PI) : 0; i.EdgeW = Mathf.Lerp(i.EdgeW, k == Raised ? edge.F("pickH") : edge.F("allH"), Ease.Follow(14, dt)); var e = i.Edge.rectTransform; e.anchorMin = e.anchorMax = new Vector2(0.5f, 1); e.anchoredPosition = i.Rt.anchoredPosition; e.localRotation = i.Rt.localRotation; float ew = i.EdgeW + 0.4f * glowUp; e.sizeDelta = new Vector2(cfg["card"].F("widthH") + 2 * ew, h + 2 * ew) * Ui.U; i.Edge.color = new Color(Cream.r, Cream.g, Cream.b, edgeA * (Motion.Reduce && waveT >= 0 ? 0.6f + 0.4f * glowUp : 1)); i.Edge.enabled = edgeA > 0.001f;
                e.SetSiblingIndex(2 * k + 2); i.Rt.SetSiblingIndex(2 * k + 3);
            }
        }
    }
}
