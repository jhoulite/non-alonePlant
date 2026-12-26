using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Slice
{
    // 畫面上的東西。位置與大小用 %W／%H（greybox_layout.json），命中範圍自己算，滑鼠和自動試玩走同一條路。
    public sealed class Ui
    {
        public const float U = 10;                                              // 畫布高 1000，1H＝10
        public sealed class Button { public string Name; public RectTransform Rt; public RawImage Disc, Icon; public float D, Alpha, Target, Pulse; public Vector2 At; public bool On => Target > 0.5f; }
        readonly SliceLibrary lib; readonly RectTransform root, worldLayer; readonly JObject cfg; readonly Camera cam; readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>(); readonly List<WorldIcon> icons = new List<WorldIcon>();
        readonly RectTransform wheel; readonly RawImage[] wheelIcons; readonly RawImage wheelHot; readonly Text line; readonly Image lineBg; readonly RawImage fade; readonly RectTransform panel; readonly Text motionText, soundText, skipText; float wheelW, lineW, lineTarget, fadeW = 1, fadeTo = 1, fadeSpeed = 1, panelW;
        static readonly Color Ink = new Color32(0x1E, 0x1B, 0x1A, 0xC8), Cream = new Color32(0xF2, 0xEB, 0xDD, 0xFF);
        public static readonly string[] Gestures = { "nod", "point", "give", "ask", "bow", "smile" };
        public bool WheelOpen, PanelOpen; public int WheelHover = -1;
        public float Aspect => cam.aspect;
        public RectTransform Root => root; readonly CanvasScaler scaler;
        public void Fit(Rect r) { root.anchorMin = r.min; root.anchorMax = r.max; root.offsetMin = root.offsetMax = Vector2.zero; scaler.referenceResolution = new Vector2(1000, 100 * U / r.height); }      // 介面和鏡頭用同一個範圍

        public Ui(SliceLibrary lib, JObject layout, Camera cam)
        {
            this.lib = lib; this.cam = cam; cfg = (JObject)layout["buttons"]; var g = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler)); g.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; var s = g.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1000, 100 * U); s.matchWidthOrHeight = 1; scaler = s; root = (RectTransform)new GameObject("Frame", typeof(RectTransform), typeof(RectMask2D)).transform; root.SetParent(g.transform, false); Fit(new Rect(0, 0, 1, 1));
            worldLayer = new GameObject("WorldIcons", typeof(RectTransform)).GetComponent<RectTransform>(); worldLayer.SetParent(root, false); worldLayer.anchorMin = Vector2.zero; worldLayer.anchorMax = Vector2.one; worldLayer.sizeDelta = Vector2.zero;
            foreach (var kv in new[] { ("leave", "btn_leave"), ("settings", "btn_settings"), ("gesture", "btn_gesture"), ("main", "btn_main_draw") }) AddButton(kv.Item1, kv.Item2, (float)cfg["items"][kv.Item1]["diameterH"], Center(kv.Item1));
            wheel = Img(root, "Wheel", "dot", new Color(0.10f, 0.09f, 0.09f, 0.72f), 45, 45); At(wheel, WheelCenter); wheelHot = Img(wheel, "Hot", "dot", new Color(1, 0.86f, 0.62f, 0.26f), 14, 14).GetComponent<RawImage>(); wheelIcons = Gestures.Select((n, i) => { var r = Img(wheel, n, "g_" + n, Cream, 8, 8); r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = WheelOffset(i) * U; return r.GetComponent<RawImage>(); }).ToArray(); wheelHot.rectTransform.anchorMin = wheelHot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); wheel.gameObject.SetActive(false);
            var font = Font.CreateDynamicFontFromOSFont(new[] { "PingFang TC", "Heiti TC", "Arial Unicode MS" }, 40);     // 切片暫用系統字型，正式版要換成有授權的字型檔
            var bg = new GameObject("LineBg", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(root, false); lineBg = bg.GetComponent<Image>(); lineBg.raycastTarget = false; At(lineBg.rectTransform, new Vector2(50, 84)); var round = lib.Tex("pill"); int half = round.width / 2;      // 台詞底條：兩端全圓、邊緣清楚，寬度跟著字走（UIUX 2026-12-25）
            lineBg.sprite = Sprite.Create(round, new Rect(0, 0, round.width, round.height), new Vector2(0.5f, 0.5f), half * 100f / (LineH / 2 * U), 0, SpriteMeshType.FullRect, Vector4.one * (half - 1)); lineBg.type = Image.Type.Sliced;
            line = Label(root, font, 4.2f, 120); At(line.rectTransform, new Vector2(50, 84));
            panel = Img(root, "Panel", null, new Color(0.10f, 0.09f, 0.09f, 0.86f), 44, 25); motionText = Label(panel, font, 3.4f, 40); soundText = Label(panel, font, 3.4f, 40); skipText = Label(panel, font, 3.4f, 40); skipText.text = "跳過這一段"; panel.gameObject.SetActive(false);
            fade = Img(root, "Fade", null, Color.black, 400, 120).GetComponent<RawImage>(); At(fade.rectTransform, new Vector2(50, 50));
        }
        Vector2 Center(string b) { var a = cfg["items"][b]["center_16x9"]; var w = cfg["items"][b]["center_19_5x9"]; float t = Mathf.InverseLerp(16f / 9, 19.5f / 9, Aspect); return new Vector2(Mathf.Lerp((float)a[0], (float)w[0], t), Mathf.Lerp((float)a[1], (float)w[1], t)); }
        Vector2 WheelCenter { get { var a = cfg["wheel"]["center_16x9"]; var w = cfg["wheel"]["center_19_5x9"]; float t = Mathf.InverseLerp(16f / 9, 19.5f / 9, Aspect); return new Vector2(Mathf.Lerp((float)a[0], (float)w[0], t), Mathf.Lerp((float)a[1], (float)w[1], t)); } }
        static Vector2 WheelOffset(int i) { float a = (90 - i * 60) * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 14.5f; }

        public RectTransform Img(Transform parent, string name, string tex, Color col, float wH, float hH)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(RawImage)); g.transform.SetParent(parent, false); var r = (RectTransform)g.transform; r.sizeDelta = new Vector2(wH, hH) * U; var i = g.GetComponent<RawImage>(); i.texture = tex == null ? null : lib.Tex(tex); i.color = col; i.raycastTarget = false; return r;
        }
        // 圓角的實心底板，大小隨便拉，圓角不變形
        public Image Rounded(Transform parent, string name, float radiusH)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(Image)); g.transform.SetParent(parent, false); var i = g.GetComponent<Image>(); i.raycastTarget = false; var t = lib.Tex("pill"); int half = t.width / 2;
            i.sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), half * 100f / (radiusH * U), 0, SpriteMeshType.FullRect, Vector4.one * (half - 1)); i.type = Image.Type.Sliced; return i;
        }
        static Text Label(Transform parent, Font f, float sizeH, float widthH) { var g = new GameObject("Text", typeof(RectTransform), typeof(Text)); g.transform.SetParent(parent, false); var t = g.GetComponent<Text>(); t.font = f; t.fontSize = Mathf.RoundToInt(sizeH * U); t.alignment = TextAnchor.MiddleCenter; t.color = Cream; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.rectTransform.sizeDelta = new Vector2(widthH, sizeH * 1.5f) * U; return t; }
        public static void At(RectTransform r, Vector2 wh) { r.anchorMin = r.anchorMax = new Vector2(wh.x / 100, 1 - wh.y / 100); r.anchoredPosition = Vector2.zero; }
        public void Texture(RawImage i, string tex) => i.texture = lib.Tex(tex);

        void AddButton(string name, string icon, float d, Vector2 at)
        {
            var disc = Img(root, "Btn_" + name, "button_disc", Ink, d, d); At(disc, at); var ic = Img(disc, "Icon", icon, Cream, d * 0.62f, d * 0.62f); buttons[name] = new Button { Name = name, Rt = disc, Disc = disc.GetComponent<RawImage>(), Icon = ic.GetComponent<RawImage>(), D = d, At = at };
        }
        public Button Btn(string n) => buttons[n];
        public void Show(string n, bool on, string icon = null) { var b = buttons[n]; b.Target = on ? 1 : 0; if (icon != null) b.Icon.texture = lib.Tex(icon); }
        public void HideAll() { foreach (var b in buttons.Values) b.Target = 0; WheelOpen = PanelOpen = false; }
        // pos：畫面 0–1，左下起算
        Vector2 ToH(Vector2 pos, Vector2 centerWH) => new Vector2((pos.x * 100 - centerWH.x) * Aspect, (1 - pos.y) * 100 - centerWH.y);
        public string ButtonAt(Vector2 pos) { float pad = (float)cfg["hitPaddingH"]; foreach (var b in buttons.Values) if (b.On && ToH(pos, b.At).magnitude <= b.D / 2 + pad) return b.Name; return null; }
        public Vector2 ButtonPos(string n) => new Vector2(buttons[n].At.x / 100, 1 - buttons[n].At.y / 100);
        public int WheelAt(Vector2 pos) { var p = ToH(pos, WheelCenter); p.y = -p.y; if (p.magnitude < 5 || p.magnitude > 25) return -1; int best = 0; for (int i = 1; i < 6; i++) if ((p - WheelOffset(i)).sqrMagnitude < (p - WheelOffset(best)).sqrMagnitude) best = i; return best; }
        public Vector2 WheelPos(string g) { var o = WheelOffset(Array.IndexOf(Gestures, g)); return new Vector2(WheelCenter.x / 100 + o.x / 100 / Aspect, 1 - WheelCenter.y / 100 + o.y / 100); }
        // 設定：減少動態、音量，拍 2–5 多一行「跳過這一段」（作者把畫面上的 » 當成下一步，2026-12-25 改放這裡）。上緣固定，多一行就往下長
        public bool SkipRow; const float PanelTop = 17.5f, RowH = 11; int Rows => SkipRow ? 3 : 2; float PanelH => Rows * RowH + 3; Vector2 PanelAt => new Vector2(80, PanelTop + PanelH / 2);
        public int PanelRow(Vector2 pos) { var p = ToH(pos, PanelAt); return Mathf.Abs(p.x) > 22 || Mathf.Abs(p.y) > PanelH / 2 ? -1 : Mathf.Clamp(Mathf.FloorToInt((p.y + PanelH / 2) / (PanelH / Rows)), 0, Rows - 1); }
        float RowY(int i) => ((Rows - 1) / 2f - i) * RowH;
        public Vector2 PanelPos(int row) => new Vector2(PanelAt.x / 100, 1 - PanelAt.y / 100 + RowY(row) / 100);
        public void PanelText(bool reduce, int volume) { motionText.text = "減少動態：" + (reduce ? "開" : "關"); soundText.text = "音量：" + (volume == 0 ? "靜音" : volume == 1 ? "小" : "正常"); }

        const float LineH = 7.5f;
        public void Line(string text) { if (text != null) { line.text = text; lineBg.rectTransform.sizeDelta = new Vector2(line.preferredWidth + 6 * U, LineH * U); } lineTarget = text == null ? 0 : 1; }
        public void Fade(float to, float sec) { fadeTo = to; fadeSpeed = 1 / Mathf.Max(0.01f, sec); }
        public float FadeNow => fadeW;

        public sealed class WorldIcon { public RectTransform Rt; public RawImage Img; public Func<Vector3> World; public Vector2 OffsetH; public float SizeH, Alpha, Target; public Color Tint = Color.white; public float Until = -1; public bool Gone, Bob; public float Pop; }
        public WorldIcon Icon(string tex, Func<Vector3> world, float sizeH, Vector2 offsetH = default, Color? tint = null, float seconds = -1)
        {
            var pic = lib.Tex(tex); var r = Img(worldLayer, "World_" + tex, tex, Color.clear, sizeH * pic.width / pic.height, sizeH); var w = new WorldIcon { Rt = r, Img = r.GetComponent<RawImage>(), World = world, OffsetH = offsetH, SizeH = sizeH, Target = 1, Tint = tint ?? Cream, Until = seconds < 0 ? -1 : (float)SliceClock.Now + seconds }; icons.Add(w); return w;
        }
        public void ClearIcons() { foreach (var i in icons) { i.Target = 0; i.Gone = true; } }
        public Vector2 IconPos(WorldIcon w) { var v = cam.WorldToViewportPoint(w.World()); return new Vector2(v.x + w.OffsetH.x / 100 / Aspect, Mathf.Min(v.y + w.OffsetH.y / 100, 0.93f)); }

        public void Tick(float dt)
        {
            foreach (var b in buttons.Values) { b.Alpha = Mathf.MoveTowards(b.Alpha, b.Target, dt * 5); b.Pulse = Mathf.MoveTowards(b.Pulse, 0, dt * 4); b.Rt.localScale = Vector3.one * (Motion.Reduce ? 1 : 1 - 0.1f * b.Pulse); var c = Ink; c.a *= b.Alpha; b.Disc.color = c; c = Cream; c.a = b.Alpha; b.Icon.color = c; }
            wheelW = Mathf.MoveTowards(wheelW, WheelOpen ? 1 : 0, dt * 7); wheel.gameObject.SetActive(wheelW > 0); wheel.localScale = Vector3.one * (Motion.Reduce ? 1 : Mathf.Lerp(0.7f, 1, Ease.Smooth(wheelW))); wheelHot.enabled = WheelHover >= 0; if (WheelHover >= 0) wheelHot.rectTransform.anchoredPosition = WheelOffset(WheelHover) * U;
            panel.gameObject.SetActive(PanelOpen); At(panel, PanelAt); panel.sizeDelta = new Vector2(44, PanelH) * U; skipText.gameObject.SetActive(SkipRow); int row = 0; foreach (var t in new[] { motionText, soundText, skipText }) t.rectTransform.anchoredPosition = new Vector2(0, RowY(row++) * U);
            lineW = Mathf.MoveTowards(lineW, lineTarget, dt * 1.4f); line.color = new Color(Cream.r, Cream.g, Cream.b, lineW); lineBg.color = new Color(Ink.r, Ink.g, Ink.b, Ink.a * lineW);      // 和按鈕同一個值：線性混色的 78% 等於設計稿的 60%
            fadeW = Mathf.MoveTowards(fadeW, fadeTo, dt * fadeSpeed); fade.color = new Color(0, 0, 0, Ease.Smooth(fadeW));
            for (int k = icons.Count - 1; k >= 0; k--)
            {
                var i = icons[k]; if (i.Until >= 0 && SliceClock.Now > i.Until) { i.Target = 0; i.Gone = true; } i.Alpha = Mathf.MoveTowards(i.Alpha, i.Target, dt * 5); i.Pop = Mathf.MoveTowards(i.Pop, 0, dt * 3.4f);
                if (i.Gone && i.Alpha <= 0) { UnityEngine.Object.Destroy(i.Rt.gameObject); icons.RemoveAt(k); continue; }
                var p = IconPos(i); i.Rt.anchorMin = i.Rt.anchorMax = p; i.Rt.anchoredPosition = i.Bob && !Motion.Reduce ? new Vector2(0, 0.6f * U * (1 + Mathf.Sin((float)SliceClock.Now * 3.2f))) : Vector2.zero; i.Rt.localScale = Vector3.one * (Motion.Reduce ? 1 : 1 + 0.35f * Mathf.Sin(i.Pop * Mathf.PI)); var c = i.Tint; c.a *= i.Alpha; i.Img.color = c;
            }
        }
    }
}
