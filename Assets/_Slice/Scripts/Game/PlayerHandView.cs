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
        sealed class Item { public int Card; public RectTransform Rt; public Vector2 At; public float Deg; public bool Fresh; }

        readonly Ui ui; readonly JToken cfg; readonly RectTransform layer; readonly List<Item> items = new List<Item>(); float up; public bool MyTurn; public int Raised = -1; public bool Visible = true; float shown;
        public PlayerHandView(Ui ui, JToken cfg) { this.ui = ui; this.cfg = cfg; layer = new GameObject("Hand", typeof(RectTransform)).GetComponent<RectTransform>(); layer.SetParent(ui.Root, false); layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one; layer.sizeDelta = Vector2.zero; layer.SetSiblingIndex(1); }
        public int Count => items.Count; public int CardAt(int i) => items[i].Card;

        public void Set(IReadOnlyList<int> cards) { foreach (var i in items) Object.Destroy(i.Rt.gameObject); items.Clear(); foreach (int c in cards) Add(c); }
        public void Add(int card)
        {
            bool ghost = card == CardGame.Ghost; float w = cfg["card"].F("widthH"), h = cfg["card"].F("heightH"); var rt = ui.Img(layer, "Card", ghost ? "card_face_joker" : "card_face", Color.white, w, h); var ic = cfg["faceIcon"]; float s = ic.F("sizeH");
            var icon = ui.Img(rt, "Icon", "face_" + Face(card), Color.white, s, s); icon.anchorMin = icon.anchorMax = new Vector2(0, 1); icon.anchoredPosition = new Vector2(ic.F("centerFromLeftH"), -ic.F("centerFromTopH")) * Ui.U; items.Add(new Item { Card = card, Rt = rt, Fresh = true });
        }
        // 成對的那兩張排到最左邊、靠在一起，和其他牌留一點空隙，輕輕起伏（減少動態時不動，牌的外圍亮一圈）
        public int PairKind = -1; const float PairGapH = 4; static readonly Color Warm = new Color(1, 0.62f, 0.22f); RawImage[] glow; float glowA;
        public void Gather(int kind) { var two = items.Where(i => i.Card != CardGame.Ghost && CardGame.Kind(i.Card) == kind).ToArray(); items.RemoveAll(i => two.Contains(i)); items.InsertRange(0, two); PairKind = kind; }
        public bool InPair(int i) => PairKind >= 0 && i < 2;
        public Vector2 VisiblePoint(int i) { float w = cfg["card"].F("widthH"), step = cfg.F("revealWidthH"); return ViewPos(i) - new Vector2(i == items.Count - 1 ? 0 : (w - step) / 2 / 100 / ui.Aspect, 0); }      // 沒被右邊那張蓋住的地方
        public int HitTest(Vector2 view)      // 右邊的牌壓在左邊上面
        {
            var p = new Vector2((view.x - 0.5f) * 100 * ui.Aspect, (1 - view.y) * 100); float w = cfg["card"].F("widthH"), h = cfg["card"].F("heightH");
            for (int k = items.Count - 1; k >= 0; k--) { var d = p - items[k].At; d.y = -d.y; d = Quaternion.Euler(0, 0, -items[k].Deg) * d; if (Mathf.Abs(d.x) <= w / 2 && Mathf.Abs(d.y) <= h / 2) return k; } return -1;
        }
        public void RemoveAt(int i) { Object.Destroy(items[i].Rt.gameObject); items.RemoveAt(i); Raised = -1; }
        public int IndexOfKind(int kind) => items.FindIndex(i => CardGame.Kind(i.Card) == kind && i.Card != CardGame.Ghost);
        public Vector2 ViewPos(int i) => new Vector2(0.5f + items[i].At.x / 100 / ui.Aspect, 1 - items[i].At.y / 100);

        public void Tick(float dt)
        {
            up = Mathf.Lerp(up, MyTurn ? cfg.F("onTurnShiftUpH") : 0, Ease.Follow(7, dt)); shown = Mathf.MoveTowards(shown, Visible ? 1 : 0, dt * 4); float top = cfg["restEdges"].F("topH") - up + (1 - Ease.Smooth(shown)) * 30, step = cfg.F("revealWidthH"), h = cfg["card"].F("heightH"), deg = cfg["fan"].F("perCardDeg"), drop = cfg["fan"].F("outerDropMaxH"), mid = (items.Count - 1) / 2f;
            if (glow == null) glow = Enumerable.Range(0, 2).Select(n => ui.Img(layer, "PairGlow", "card_face", Color.clear, cfg["card"].F("widthH") + 2.4f, h + 2.4f).GetComponent<RawImage>()).ToArray(); glowA = Mathf.MoveTowards(glowA, PairKind >= 0 && Motion.Reduce ? 1 : 0, dt * 5); for (int n = 0; n < 2; n++) { glow[n].transform.SetSiblingIndex(n); glow[n].color = new Color(Warm.r, Warm.g, Warm.b, glowA); }
            for (int k = 0; k < items.Count; k++)
            {
                var i = items[k]; float t = k - mid; bool pair = InPair(k); var to = new Vector2(t * step + (PairKind < 0 ? 0 : pair ? -PairGapH / 2 : PairGapH / 2), top + h / 2 + drop * (t / 3) * (t / 3) - (k == Raised ? 3.5f : 0) - (pair && !Motion.Reduce ? 1.1f * (1 + Mathf.Sin((float)SliceClock.Now * 3.2f)) : 0)); if (i.Fresh) { i.At = to + new Vector2(0, 9); i.Fresh = false; } i.At = Vector2.Lerp(i.At, to, Ease.Follow(9, dt)); i.Deg = Mathf.Lerp(i.Deg, -t * deg, Ease.Follow(9, dt));
                if (pair && glow != null) { var r = glow[k].rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 1); r.anchoredPosition = new Vector2(i.At.x, -i.At.y) * Ui.U; r.localRotation = Quaternion.Euler(0, 0, i.Deg); }
                i.Rt.anchorMin = i.Rt.anchorMax = new Vector2(0.5f, 1); i.Rt.anchoredPosition = new Vector2(i.At.x, -i.At.y) * Ui.U; i.Rt.localRotation = Quaternion.Euler(0, 0, i.Deg); i.Rt.SetSiblingIndex(k + 2);
            }
        }
    }
}
