using System.Collections.Generic;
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
        public int Count => items.Count;

        public void Set(IReadOnlyList<int> cards) { foreach (var i in items) Object.Destroy(i.Rt.gameObject); items.Clear(); foreach (int c in cards) Add(c); }
        public void Add(int card)
        {
            bool ghost = card == CardGame.Ghost; float w = cfg["card"].F("widthH"), h = cfg["card"].F("heightH"); var rt = ui.Img(layer, "Card", ghost ? "card_face_joker" : "card_face", Color.white, w, h); var ic = cfg["faceIcon"]; float s = ic.F("sizeH");
            var icon = ui.Img(rt, "Icon", "face_" + Face(card), Color.white, s, s); icon.anchorMin = icon.anchorMax = new Vector2(0, 1); icon.anchoredPosition = new Vector2(ic.F("centerFromLeftH"), -ic.F("centerFromTopH")) * Ui.U; items.Add(new Item { Card = card, Rt = rt, Fresh = true });
        }
        public void RemoveAt(int i) { Object.Destroy(items[i].Rt.gameObject); items.RemoveAt(i); Raised = -1; }
        public int IndexOfKind(int kind) => items.FindIndex(i => CardGame.Kind(i.Card) == kind && i.Card != CardGame.Ghost);
        public Vector2 ViewPos(int i) => new Vector2(0.5f + items[i].At.x / 100 / ui.Aspect, 1 - items[i].At.y / 100);

        public void Tick(float dt)
        {
            up = Mathf.Lerp(up, MyTurn ? cfg.F("onTurnShiftUpH") : 0, Ease.Follow(7, dt)); shown = Mathf.MoveTowards(shown, Visible ? 1 : 0, dt * 4); float top = cfg["restEdges"].F("topH") - up + (1 - Ease.Smooth(shown)) * 30, step = cfg.F("revealWidthH"), h = cfg["card"].F("heightH"), deg = cfg["fan"].F("perCardDeg"), drop = cfg["fan"].F("outerDropMaxH"), mid = (items.Count - 1) / 2f;
            for (int k = 0; k < items.Count; k++)
            {
                var i = items[k]; float t = k - mid; var to = new Vector2(t * step, top + h / 2 + drop * (t / 3) * (t / 3) - (k == Raised ? 3.5f : 0)); if (i.Fresh) { i.At = to + new Vector2(0, 9); i.Fresh = false; } i.At = Vector2.Lerp(i.At, to, Ease.Follow(9, dt)); i.Deg = Mathf.Lerp(i.Deg, -t * deg, Ease.Follow(9, dt));
                i.Rt.anchorMin = i.Rt.anchorMax = new Vector2(0.5f, 1); i.Rt.anchoredPosition = new Vector2(i.At.x, -i.At.y) * Ui.U; i.Rt.localRotation = Quaternion.Euler(0, 0, i.Deg); i.Rt.SetSiblingIndex(k);
            }
        }
    }
}
