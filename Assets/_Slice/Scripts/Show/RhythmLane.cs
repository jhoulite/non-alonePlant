using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Slice
{
    // 敲鍋時一個人的一排圈（UIUX §10-2）。陌生人的跟著他的頭，玩家的在鍋子下面；同色，靠位置分辨。
    public sealed class RhythmLane
    {
        static readonly Color Cream = new Color32(0xFA, 0xF2, 0xE0, 0xFF), Ink = new Color32(0x1E, 0x1B, 0x1A, 0xD8); static readonly float[] EdgeScale = { 0.90f, 0.80f, 0.70f };
        sealed class Mark { public Ui.WorldIcon Plate, Outer, Ring, Dot; public Ui.WorldIcon[] Edge; }
        readonly Mark[] marks; readonly float sizeH, restH, restAlpha, missedAlpha, outerScale; public bool Shown { get; private set; } public int Closing { get; private set; } = -1;

        public RhythmLane(Ui ui, Func<Vector3> at, JToken place, JToken look, int n)
        {
            sizeH = place.F("sizeH"); float gap = place.F("gapH"), up = place.F("upH"), right = place.F("rightH"); restH = look.F("restDotH"); restAlpha = look.F("restAlpha"); missedAlpha = look.F("missedAlpha"); outerScale = look.F("outerScale");
            Ui.WorldIcon Icon(string tex, int i) { var w = ui.Icon(tex, at, sizeH, new Vector2((i - (n - 1) / 2f) * gap + right, up), Color.clear); w.Target = 0; return w; }
            marks = Enumerable.Range(0, n).Select(i => new Mark { Plate = Icon("dot", i) }).ToArray();      // 底色先畫，縮圈才不會被隔壁的底色蓋住
            for (int i = 0; i < n; i++) { marks[i].Outer = Icon("tap_ring", i); marks[i].Ring = Icon("tap_ring", i); marks[i].Edge = EdgeScale.Select(_ => Icon("tap_ring", i)).ToArray(); marks[i].Dot = Icon("dot", i); }
        }
        public void Show(bool on) { Shown = on; if (!on) Closing = -1; foreach (var m in marks) foreach (var w in new[] { m.Plate, m.Outer, m.Ring, m.Dot }.Concat(m.Edge)) w.Target = on ? 1 : 0; }
        static void Paint(Ui.WorldIcon w, Color c, float alpha, float size) { c.a *= alpha; w.Tint = c; w.Rt.sizeDelta = Vector2.one * Ui.U * size; }

        // approach 見 RhythmCue：1 剛出現、0 貼上、負的沒有在縮
        public void Set(int i, bool target, bool filled, bool missed, double approach)
        {
            var m = marks[i]; float a = missed ? missedAlpha : 1; bool closing = target && !filled && approach >= 0; if (closing) Closing = i; else if (Closing == i) Closing = -1;
            if (!target) { Paint(m.Plate, Ink, restAlpha, restH * 1.8f); Paint(m.Dot, Cream, restAlpha, restH); foreach (var w in m.Edge.Append(m.Outer).Append(m.Ring)) Paint(w, Cream, 0, sizeH); return; }
            Paint(m.Plate, Ink, a, sizeH * 1.22f); Paint(m.Ring, Cream, a, sizeH); Paint(m.Dot, Cream, filled ? 1 : 0, sizeH);
            int edge = closing && Motion.Reduce ? RhythmCue.EdgeSteps(approach) : 0; for (int k = 0; k < m.Edge.Length; k++) Paint(m.Edge[k], Cream, k < edge ? 1 : 0, sizeH * EdgeScale[k]);
            float near = 1 - (float)Math.Max(0, approach); Paint(m.Outer, Cream, closing && !Motion.Reduce ? Mathf.Lerp(0.35f, 1, near) : 0, sizeH * Mathf.Lerp(outerScale, 1, near));
        }
        public void Pop(int i) { marks[i].Dot.Pop = marks[i].Ring.Pop = marks[i].Plate.Pop = 1; }
        public bool Filled(int i) => marks[i].Dot.Tint.a > 0.9f;
        public float OuterScale(int i) => marks[i].Outer.Tint.a > 0 ? marks[i].Outer.Rt.sizeDelta.x / Ui.U / sizeH : 0;      // 檢查用
        public Vector2 At(Ui ui, int i) => ui.IconPos(marks[i].Ring);
    }
}
