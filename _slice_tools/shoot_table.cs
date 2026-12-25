using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;

// 疊上手牌與按鈕、截圖，並把每樣東西在畫面上的範圍換算成 %W / %H，自動對照 UIUX 的界線。
// 介面只在記憶體裡，不存進場景。要截哪些由 _slice_tools/shots.json 決定。

EditorSceneManager.OpenScene("Assets/_Slice/Scenes/CardTable.unity");
var log = new StringBuilder();
var cfg = JObject.Parse(File.ReadAllText("Assets/_Slice/greybox_layout.json"));
var shots = JObject.Parse(File.ReadAllText("_slice_tools/shots.json"));
var cam = GameObject.Find("CaptureCam").GetComponent<Camera>();
Func<string, Texture2D> T = n => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Slice/Textures/" + n + ".png");
var temp = new List<GameObject>();

Func<RenderTexture, Canvas> newCanvas = rt => {
    var g = new GameObject("UI", typeof(Canvas)); temp.Add(g);
    var c = g.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f; return c;
};
// 中心點 (x,y) 單位為像素、從左上角算
Func<Transform, string, Texture2D, Color, float, float, float, float, float, RectTransform> img = (parent, name, tex, col, x, y, w, h, deg) => {
    var g = new GameObject(name, typeof(RectTransform), typeof(RawImage)); g.transform.SetParent(parent, false);
    var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f);
    r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, -y); r.localRotation = Quaternion.Euler(0, 0, deg);
    var i = g.GetComponent<RawImage>(); i.texture = tex; i.color = col; return r;
};
var icon = cfg["playerHand"]["faceIcon"]; float cornerH = (float)icon["cornerSizeH"], marginH = (float)icon["cornerMarginH"], centerH = (float)icon["centerIconH"], centerY = (float)icon["centerIconCenterFromTopH"];
float cardW = (float)cfg["playerHand"]["card"]["widthH"], cardH = (float)cfg["playerHand"]["card"]["heightH"];
Action<Transform, string, float, float, float, float> card = (parent, face, x, y, deg, u) => {
    bool joker = face == "joker";
    var c = img(parent, "Card_" + face, T(joker ? "card_face_joker" : "card_face"), Color.white, x, y, cardW * u, cardH * u, deg);
    img(c, "Corner", T("face_" + face), Color.white, (marginH + cornerH / 2) * u, (marginH + cornerH / 2) * u, cornerH * u, cornerH * u, 0);
    img(c, "Center", T("face_" + face), Color.white, cardW / 2 * u, centerY * u, centerH * u, centerH * u, 0);
};

Action<RenderTexture, string, bool> save = (rt, path, gray) => {
    var p = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
    t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); RenderTexture.active = p;
    if (gray) { var px = t.GetPixels32(); for (int i = 0; i < px.Length; i++) { byte l = (byte)Mathf.RoundToInt(px[i].r * 0.2126f + px[i].g * 0.7152f + px[i].b * 0.0722f); px[i] = new Color32(l, l, l, 255); } t.SetPixels32(px); }
    t.Apply(); Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
};

Func<IEnumerable<MeshFilter>, Rect> area = mfs => {
    Vector2 lo = Vector2.one * 1e9f, hi = -Vector2.one * 1e9f;
    foreach (var mf in mfs) foreach (var v in mf.sharedMesh.vertices) { var s = cam.WorldToViewportPoint(mf.transform.TransformPoint(v)); var q = new Vector2(s.x * 100, (1 - s.y) * 100); lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
    return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
};
Func<string, string, Rect> partOf = (root, part) => area(GameObject.Find(root).GetComponentsInChildren<MeshFilter>().Where(m => part == null || m.name == part));

string outDir = (string)shots["outDir"];
foreach (var s in shots["shots"]) {
    int W = (int)s["w"], H = (int)s["h"]; float u = H / 100f; bool wide = W / (float)H > 2f; string asp = wide ? "19_5x9" : "16x9";
    var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; rt.Create();
    int mask = cam.cullingMask; var bg = cam.backgroundColor;
    cam.targetTexture = rt; cam.aspect = W / (float)H;
    var cv = newCanvas(rt); Canvas.ForceUpdateCanvases();
    string kind = (string)s["kind"];

    if (kind == "faces") {
        cam.cullingMask = 1 << 5; cam.backgroundColor = new Color(0.36f, 0.36f, 0.38f);
        var all = new[] { "1_tomato", "2_chili", "3_pot", "4_firewood", "5_spoon", "6_fish", "7_mushroom", "8_tent", "9_blanket", "joker" };
        float step = (W / u - cardW - 6f) / 9f;
        for (int i = 0; i < 10; i++) card(cv.transform, all[i], (3f + cardW / 2 + i * step) * u, 50 * u, 0, u);
    } else {
        // 手牌
        var hand = s["hand"].Select(x => (string)x).ToArray(); int n = hand.Length; float mid = (n - 1) / 2f;
        float top = (float)cfg["playerHand"]["restEdges"]["topH"] - ((bool)s["playerTurn"] ? (float)cfg["playerHand"]["onTurnShiftUpH"] : 0);
        float expose = (float)cfg["playerHand"]["revealWidthH"], deg = (float)cfg["playerHand"]["fan"]["perCardDeg"], drop = (float)cfg["playerHand"]["fan"]["outerDropMaxH"];
        for (int i = 0; i < n; i++) { float t = i - mid; card(cv.transform, hand[i], W / 2f + t * expose * u, (top + cardH / 2 + drop * (t / 3f) * (t / 3f)) * u, -t * deg, u); }
        // 按鈕
        var ink = new Color32(0x1E, 0x1B, 0x1A, 0xC8);
        foreach (var kv in new Dictionary<string, string> { { "leave", "btn_leave" }, { "settings", "btn_settings" }, { "gesture", "btn_gesture" }, { "main", "btn_main_draw" } }) {
            var b = cfg["buttons"]["items"][kv.Key]; float d = (float)b["diameterH"] * u; var c = b["center_" + asp];
            var disc = img(cv.transform, "Btn_" + kv.Key, T("button_disc"), ink, (float)c[0] / 100f * W, (float)c[1] / 100f * H, d, d, 0);
            img(disc, "Icon", T(kv.Value), Color.white, d / 2, d / 2, d * 0.62f, d * 0.62f, 0);
        }
        // 對照界線
        var safe = cfg["safeArea"]["mustNotBeCovered"]; float x0 = (float)safe["horizontalW"][0], x1 = (float)safe["horizontalW"][1], y0 = (float)safe["verticalH"][0], y1 = (float)safe["verticalH"][1];
        log.AppendLine("-- " + W + "x" + H + "  safe W " + x0 + "-" + x1 + ", H " + y0 + "-" + y1 + "; hand top " + top + "H");
        var items = new Dictionary<string, Rect> { { "stranger head", partOf("Seat_stranger", "Head") }, { "stranger eyes", partOf("Seat_stranger", "Eyes") }, { "grandpa head", partOf("Seat_grandpa", "Head") }, { "grandpa eyes", partOf("Seat_grandpa", "Eyes") },
            { "pot", partOf("Pot", null) }, { "card pile", partOf("CardPile", null) }, { "stranger hand", partOf("Fan_stranger", null) }, { "grandpa hand", partOf("Fan_grandpa", null) } };
        var ph = partOf("Seat_player", "Head");
        foreach (var kv in items) { var r = kv.Value; bool ok = r.xMin >= x0 && r.xMax <= x1 && r.yMin >= y0 && r.yMax <= y1;
            log.AppendLine(string.Format("  {0,-14} W {1,5:0.0}-{2,5:0.0}  H {3,5:0.0}-{4,5:0.0}  {5}{6}", kv.Key, r.xMin, r.xMax, r.yMin, r.yMax, ok ? "ok" : "OUT", r.Overlaps(ph) ? "  overlaps player head box" : "")); }
        log.AppendLine(string.Format("  {0,-14} W {1,5:0.0}-{2,5:0.0}  H {3,5:0.0}-{4,5:0.0}  {5}", "player head", ph.xMin, ph.xMax, ph.yMin, ph.yMax, ph.yMax <= top ? "ok (above hand)" : "COVERED by hand"));
        var one = GameObject.Find("Fan_stranger").transform; var p0 = cam.WorldToViewportPoint(one.GetChild(3).position); var p1 = cam.WorldToViewportPoint(one.GetChild(4).position);
        log.AppendLine(string.Format("  stranger card exposed width = {0:0.0}H (min 5)", (p1.x - p0.x) * W / H * 100f));
    }
    foreach (var t in cv.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;
    Canvas.ForceUpdateCanvases(); cam.Render();
    save(rt, Path.Combine(outDir, (string)s["name"] + ".png"), false);
    if ((bool)s["gray"]) save(rt, Path.Combine(outDir, (string)s["name"] + "_灰階.png"), true);
    cam.targetTexture = null; cam.ResetAspect(); cam.cullingMask = mask; cam.backgroundColor = bg;
    foreach (var g in temp) UnityEngine.Object.DestroyImmediate(g); temp.Clear(); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
}
return log.ToString();
