using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Slice
{
    // 誰抽誰：一串圓點從被抽的牌連到抽牌的人，越大的那端就是牌要去的地方（UIUX §10-3）。只收兩個位置，不知道牌的內容。
    public sealed class DrawArc
    {
        public readonly struct Dot { public readonly Vector2 At; public readonly float Size, Alpha; public Dot(Vector2 at, float size, float alpha) { At = at; Size = size; Alpha = alpha; } }
        static readonly Color Cream = new Color32(0xFA, 0xF2, 0xE0, 0xFF), Ink = new Color32(0x1E, 0x1B, 0x1A, 0xFF);

        // 位置、大小都用 H（畫面高的 %），y 往上。flow 0–1：往前走了幾分之一格
        public static List<Dot> Dots(Vector2 from, Vector2 to, float bow, float gap, float sizeFrom, float sizeTo, float flow)
        {
            float len = 0; var last = from; for (int i = 1; i <= 32; i++) { var p = Point(from, to, bow, i / 32f); len += (p - last).magnitude; last = p; }
            int n = Mathf.Max(2, Mathf.RoundToInt(len / gap)); var dots = new List<Dot>(n);
            for (int k = 0; k < n; k++) { float at = k + flow, s = at / n; dots.Add(new Dot(Point(from, to, bow, s), Mathf.Lerp(sizeFrom, sizeTo, s), k == 0 && flow > 0 ? Mathf.Clamp01(at) : Mathf.Clamp01(n - at))); } return dots;      // 頭尾淡入淡出，流動才不會跳
        }
        public static Vector2 Point(Vector2 from, Vector2 to, float bow, float t) => Vector2.Lerp(from, to, t) + Vector2.up * (bow * 4 * t * (1 - t));

        // 從一排牌的外緣、朝對方的那一側出發，才不會壓在牌上
        public static Vector2 Leave(Rect box, Vector2 towards) { var c = box.center; var d = towards - c; float k = Mathf.Min(Mathf.Abs(d.x) < 1e-4f ? 1e4f : box.width * 0.5f / Mathf.Abs(d.x), Mathf.Abs(d.y) < 1e-4f ? 1e4f : box.height * 0.5f / Mathf.Abs(d.y)); return c + d * Mathf.Min(k, 1); }

        readonly Ui ui; readonly JToken cfg; readonly RectTransform layer; readonly List<(RawImage edge, RawImage dot)> pool = new List<(RawImage, RawImage)>(); Func<Vector2> from, to; float shown, flow; bool on;
        public DrawArc(Ui ui, JToken cfg) { this.ui = ui; this.cfg = cfg; layer = new GameObject("DrawArc", typeof(RectTransform)).GetComponent<RectTransform>(); layer.SetParent(ui.Root, false); layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one; layer.sizeDelta = Vector2.zero; layer.SetSiblingIndex(1); }      // 畫在場景上面、手牌和按鈕下面
        public bool On => on; public float Shown => shown; public float Bow => cfg.F("bowH");
        // 兩端用 H（畫面高的 %，左下起算）
        public void Show(Func<Vector2> from, Func<Vector2> to) { this.from = from; this.to = to; on = true; }
        public void Hide() => on = false;
        public List<Dot> Now() => from == null ? new List<Dot>() : Dots(from(), to(), Bow, cfg.F("gapH"), cfg.F("smallH"), cfg.F("largeH"), Motion.Reduce ? 0 : flow);
        public void Tick(float dt)
        {
            shown = Mathf.MoveTowards(shown, on ? 1 : 0, dt / cfg.F("fadeSec")); flow = Mathf.Repeat(flow + dt * cfg.F("flowHPerSec") / cfg.F("gapH"), 1); bool any = shown > 0 && from != null; if (layer.gameObject.activeSelf != any) layer.gameObject.SetActive(any); if (!any) return;
            var dots = Now(); while (pool.Count < dots.Count) pool.Add((ui.Img(layer, "Edge", "dot", Color.clear, 1, 1).GetComponent<RawImage>(), ui.Img(layer, "Dot", "dot", Color.clear, 1, 1).GetComponent<RawImage>()));
            for (int i = 0; i < pool.Count; i++)
            {
                bool use = i < dots.Count; pool[i].edge.enabled = pool[i].dot.enabled = use; if (!use) continue; var d = dots[i]; float a = d.Alpha * shown * cfg.F("alpha");
                foreach (var (img, size, col) in new[] { (pool[i].edge, d.Size + 2 * cfg.F("edgeH"), Ink), (pool[i].dot, d.Size, Cream) }) { var r = img.rectTransform; r.anchorMin = r.anchorMax = Vector2.zero; r.anchoredPosition = d.At * Ui.U; r.sizeDelta = Vector2.one * size * Ui.U; var c = col; c.a = a; img.color = c; }
            }
        }
    }
}
