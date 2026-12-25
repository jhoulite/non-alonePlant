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
// 姿勢、牌扇、介面只在記憶體裡，不存進場景。要截哪些由 _slice_tools/shots.json 決定。

EditorSceneManager.OpenScene("Assets/_Slice/Scenes/CardTable.unity");
var log = new StringBuilder();
var cfg = JObject.Parse(File.ReadAllText("Assets/_Slice/greybox_layout.json"));
var shots = JObject.Parse(File.ReadAllText("_slice_tools/shots.json"));
var cam = GameObject.Find("CaptureCam").GetComponent<Camera>();
Func<string, Texture2D> T = n => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Slice/Textures/" + n + ".png");
var temp = new List<GameObject>();
var sc = cfg["scene"]; Func<JToken, Vector3> v3 = t => new Vector3((float)t[0], (float)t[1], (float)t[2]);
Func<string, Material> M = n => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Slice/Materials/" + n + ".mat");
Func<string, string, Transform> joint = (seat, n) => GameObject.Find("Seat_" + seat).GetComponentsInChildren<Transform>(true).First(x => x.name == n);

// 手臂：給手的目標點，算上臂與前臂的角度（部件的手臂方向是自己的 -Y）
Action<string, string, Vector3> reach = (seat, side, local) => {
    var root = GameObject.Find("Seat_" + seat).transform; var up = joint(seat, "ArmUpper_" + side); var low = joint(seat, "ArmLower_" + side); var hold = joint(seat, "Hold_" + side);
    float a = Vector3.Distance(up.position, low.position), b = Vector3.Distance(low.position, hold.position); var to = root.TransformPoint(local) - up.position;
    float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.005f); var dir = to.normalized;
    var outward = root.right * (side == "R" ? 1 : -1) - root.up * 0.6f; var bend = Vector3.ProjectOnPlane(outward, dir).normalized;
    float cos = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1f, 1f); var elbow = up.position + dir * (a * cos) + bend * (a * Mathf.Sqrt(1 - cos * cos));
    var hand = up.position + dir * d; up.rotation = Quaternion.FromToRotation(Vector3.down, elbow - up.position); low.rotation = Quaternion.FromToRotation(Vector3.down, hand - low.position);
};
Action<string> pose = turn => {
    foreach (var seat in new[] { "stranger", "grandpa", "player" }) {
        var p = sc["poses"][turn][seat]; joint(seat, "Body").localRotation = Quaternion.Euler((float)p["lean"], 0, (float)(p["roll"] ?? 0f));
        var h = joint(seat, "Head"); h.rotation = Quaternion.LookRotation(v3(p["look"]) - (h.position + Vector3.up * 0.27f));
        foreach (var side in new[] { "L", "R" }) if (p["hand" + side] != null) reach(seat, side, v3(p["hand" + side]));
        if (p["hold"] == null) continue;
        string s1 = (string)p["holdHand"], s2 = s1 == "R" ? "L" : "R"; reach(seat, s1, v3(p["hold"])); if (p["rest"] != null) reach(seat, s2, v3(p["rest"]));
        joint(seat, "ArmLower_" + s1).GetComponent<Renderer>().sharedMaterial = M("CharacterHand"); joint(seat, "ArmLower_" + s2).GetComponent<Renderer>().sharedMaterial = M("Character");
    }
};
// 牌扇：以拿牌的手為軸，像真的拿在手上那樣張開；面向鏡頭，大小用畫面高的 % 換算
Func<string, string, string, int, int, string> fan = (seat, state, turn, n, raised) => {
    var f = sc["fans"][state]; var hand = joint(seat, "Hold_" + (string)sc["poses"][turn][seat]["holdHand"]).position; var rot = cam.transform.rotation;
    var pos = hand + (cam.transform.position - hand).normalized * (float)f["towardCameraM"];
    float m = 2f * Vector3.Dot(pos - cam.transform.position, rot * Vector3.forward) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 100f;
    float w = (float)f["cardWidthH"], h = (float)f["cardHeightH"], a = (float)f["perCardDeg"], rb = (float)f["exposeBottomH"] / (2f * Mathf.Sin(a * 0.5f * Mathf.Deg2Rad)), up = (float)f["handUpH"];
    var root = new GameObject("Fan_" + seat); temp.Add(root); root.transform.SetPositionAndRotation(pos, rot);
    for (int i = 0; i < n; i++) {
        float t = (i - (n - 1) * 0.5f) * a, r = rb + h * 0.5f + (i == raised ? (float)f["liftH"] : 0);
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = i == raised ? "Raised" : "Back"; UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>()); q.transform.SetParent(root.transform, false);
        var re = q.GetComponent<Renderer>(); re.sharedMaterial = M("CardBack"); re.shadowCastingMode = ShadowCastingMode.Off;
        q.transform.localScale = new Vector3(w * m, h * m, 1); q.transform.localRotation = Quaternion.Euler(0, 0, -t);
        q.transform.localPosition = new Vector3(Mathf.Sin(t * Mathf.Deg2Rad) * r * m, (Mathf.Cos(t * Mathf.Deg2Rad) * r - rb - up) * m, -0.006f * i);
    }
    return string.Format("  {0} fan: {1} cards {2}, exposed width bottom {3:0.0}H / middle {4:0.0}H", seat, n, state, (float)f["exposeBottomH"], 2 * (rb + h / 2) * Mathf.Sin(a * 0.5f * Mathf.Deg2Rad));
};

// 實際露出多少：低解析度深度圖，逐像素看最前面是誰，再扣掉被手牌與按鈕蓋住的
Func<float, int, float, string> visibility = (aspect, handCount, handTop) => {
    int H = 432, W = Mathf.RoundToInt(H * aspect); var depth = Enumerable.Repeat(1e9f, W * H).ToArray(); var id = new int[W * H]; var depth2 = (float[])depth.Clone(); var id2 = new int[W * H]; var names = new List<string> { "" }; var solo = new List<HashSet<int>> { new HashSet<int>() };
    Func<string, int> nid = n => { int k = names.IndexOf(n); if (k < 0) { names.Add(n); solo.Add(new HashSet<int>()); k = names.Count - 1; } return k; };
    foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude)) {
        var root = mf.transform.root.name; if (root == "Ground") continue;
        var vs = mf.sharedMesh.vertices; var sp = vs.Select(v => cam.transform.InverseTransformPoint(mf.transform.TransformPoint(v))).ToArray(); var tr = mf.sharedMesh.triangles;
        float k = H * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        for (int i = 0; i < tr.Length; i += 3) {
            Vector3 a = sp[tr[i]], b = sp[tr[i + 1]], c = sp[tr[i + 2]];
            string name = root + (mf.name.StartsWith("Flame") ? "/flame" : mf.name == "Logs" ? "/logs" : mf.name == "Head" ? "/head" : mf.name == "Eyes" ? ((vs[tr[i]].x + vs[tr[i + 1]].x + vs[tr[i + 2]].x) > 0 ? "/eye R" : "/eye L") : "");
            int n = nid(name); Vector2 A = new Vector2(W * 0.5f + a.x / a.z * k, H * 0.5f - a.y / a.z * k), B = new Vector2(W * 0.5f + b.x / b.z * k, H * 0.5f - b.y / b.z * k), C = new Vector2(W * 0.5f + c.x / c.z * k, H * 0.5f - c.y / c.z * k);
            float area = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x); if (Mathf.Abs(area) < 1e-6f) continue;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x)))), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x)))), y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y)))), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y))));
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) {
                float px = x + 0.5f, py = y + 0.5f, u = ((C.x - B.x) * (py - B.y) - (C.y - B.y) * (px - B.x)) / area, v = ((A.x - C.x) * (py - C.y) - (A.y - C.y) * (px - C.x)) / area, w = 1 - u - v;
                if (u < 0 || v < 0 || w < 0) continue; int o = y * W + x; solo[n].Add(o); float z = 1f / (u / a.z + v / b.z + w / c.z); if (z < depth[o]) { depth[o] = z; id[o] = n; } if (root != "Seat_player" && z < depth2[o]) { depth2[o] = z; id2[o] = n; }
            }
        }
    }
    float half = ((handCount - 1) * (float)cfg["playerHand"]["revealWidthH"] + (float)cfg["playerHand"]["card"]["widthH"]) * 0.5f / 100f * H;
    Func<int, bool> ui = o => Mathf.Abs(o % W - W * 0.5f) < half && o / W > (handTop + 0.5f) / 100f * H;
    var sb = new StringBuilder("  visible %:");
    foreach (var n in new[] { "Campfire/flame", "Campfire/logs", "Seat_stranger/eye L", "Seat_stranger/eye R", "Seat_grandpa/eye L", "Seat_grandpa/eye R", "Seat_player/head", "Seat_stranger/head", "Seat_grandpa/head", "Pot", "CardPile" }) {
        int k = nid(n); int all = solo[k].Count, seen = solo[k].Count(o => id[o] == k && !ui(o)); sb.Append(string.Format("  {0}={1:0}", n.Replace("Seat_", ""), all == 0 ? 0 : 100f * seen / all)); }
    foreach (var n in new[] { "Campfire/flame", "Campfire/logs", "Campfire" }) { int k = nid(n); int free = solo[k].Count(o => id2[o] == k), now = solo[k].Count(o => id[o] == k && !ui(o)); sb.Append(string.Format("\n  {0} hidden by player: {1:0}%", n, 100f * (free - now) / Mathf.Max(1, free))); }
    return sb.ToString();
};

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
var icon = cfg["playerHand"]["faceIcon"]; float iconH = (float)icon["sizeH"], iconX = (float)icon["centerFromLeftH"], iconY = (float)icon["centerFromTopH"], largeH = (float)icon["largeSizeH"];
float cardW = (float)cfg["playerHand"]["card"]["widthH"], cardH = (float)cfg["playerHand"]["card"]["heightH"];
Action<Transform, string, float, float, float, float, bool> card = (parent, face, x, y, deg, u, large) => {
    bool joker = face == "joker";
    var c = img(parent, "Card_" + face, T(joker ? "card_face_joker" : "card_face"), Color.white, x, y, cardW * u, cardH * u, deg);
    if (large) img(c, "Large", T("face_" + face), Color.white, cardW / 2 * u, cardH / 2 * u, largeH * u, largeH * u, 0);
    else img(c, "Icon", T("face_" + face), Color.white, iconX * u, iconY * u, iconH * u, iconH * u, 0);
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
        for (int i = 0; i < 10; i++) { card(cv.transform, all[i], (3f + cardW / 2 + i * step) * u, 30 * u, 0, u, false); card(cv.transform, all[i], (3f + cardW / 2 + i * step) * u, 70 * u, 0, u, true); }
    } else {
        string turn = (string)s["turn"]; int raised = (int)s["raised"]; bool myTurn = turn == "player"; pose(turn);
        var note = fan("stranger", (string)s["strangerFan"], turn, (int)s["strangerCards"], raised) + "\n" + fan("grandpa", "closed", turn, (int)s["grandpaCards"], -1);
        // 手牌
        var hand = s["hand"].Select(x => (string)x).ToArray(); int n = hand.Length; float mid = (n - 1) / 2f;
        float top = (float)cfg["playerHand"]["restEdges"]["topH"] - (myTurn ? (float)cfg["playerHand"]["onTurnShiftUpH"] : 0);
        float expose = (float)cfg["playerHand"]["revealWidthH"], deg = (float)cfg["playerHand"]["fan"]["perCardDeg"], drop = (float)cfg["playerHand"]["fan"]["outerDropMaxH"];
        for (int i = 0; i < n; i++) { float t = i - mid; card(cv.transform, hand[i], W / 2f + t * expose * u, (top + cardH / 2 + drop * (t / 3f) * (t / 3f)) * u, -t * deg, u, false); }
        // 按鈕：主按鈕只在有牌被選中抬起時出現
        var ink = new Color32(0x1E, 0x1B, 0x1A, 0xC8);
        foreach (var kv in new Dictionary<string, string> { { "leave", "btn_leave" }, { "settings", "btn_settings" }, { "gesture", "btn_gesture" }, { "main", "btn_main_draw" } }) {
            if (kv.Key == "main" && !(myTurn && raised >= 0)) continue;
            var b = cfg["buttons"]["items"][kv.Key]; float d = (float)b["diameterH"] * u; var c = b["center_" + asp];
            var disc = img(cv.transform, "Btn_" + kv.Key, T("button_disc"), ink, (float)c[0] / 100f * W, (float)c[1] / 100f * H, d, d, 0);
            img(disc, "Icon", T(kv.Value), Color.white, d / 2, d / 2, d * 0.62f, d * 0.62f, 0);
        }
        // 對照界線
        var safe = cfg["safeArea"]["mustNotBeCovered"]; float x0 = (float)safe["horizontalW"][0], x1 = (float)safe["horizontalW"][1], y0 = (float)safe["verticalH"][0], y1 = (float)safe["verticalH"][1];
        log.AppendLine("-- " + W + "x" + H + "  safe W " + x0 + "-" + x1 + ", H " + y0 + "-" + y1 + "; turn=" + turn + "; hand top " + top + "H");
        var items = new Dictionary<string, Rect> { { "stranger head", partOf("Seat_stranger", "Head") }, { "stranger eyes", partOf("Seat_stranger", "Eyes") }, { "grandpa head", partOf("Seat_grandpa", "Head") }, { "grandpa eyes", partOf("Seat_grandpa", "Eyes") },
            { "pot", partOf("Pot", null) }, { "card pile", partOf("CardPile", null) }, { "stranger hand", partOf("Fan_stranger", null) }, { "grandpa hand", partOf("Fan_grandpa", null) } };
        var ph = partOf("Seat_player", "Head");
        foreach (var kv in items) { var r = kv.Value; bool ok = r.xMin >= x0 && r.xMax <= x1 && r.yMin >= y0 && r.yMax <= y1;
            log.AppendLine(string.Format("  {0,-14} W {1,5:0.0}-{2,5:0.0}  H {3,5:0.0}-{4,5:0.0}  {5}{6}", kv.Key, r.xMin, r.xMax, r.yMin, r.yMax, ok ? "ok" : "OUT", "")); }
        log.AppendLine(string.Format("  {0,-14} W {1,5:0.0}-{2,5:0.0}  H {3,5:0.0}-{4,5:0.0}  {5}", "player head", ph.xMin, ph.xMax, ph.yMin, ph.yMax, ph.yMax <= top ? "ok (above hand)" : "COVERED by hand"));
        log.AppendLine(note); log.AppendLine(visibility(W / (float)H, n, top));
    }
    foreach (var t in cv.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;
    Canvas.ForceUpdateCanvases(); cam.Render();
    save(rt, Path.Combine(outDir, (string)s["name"] + ".png"), false);
    if ((bool)s["gray"]) save(rt, Path.Combine(outDir, (string)s["name"] + "_灰階.png"), true);
    cam.targetTexture = null; cam.ResetAspect(); cam.cullingMask = mask; cam.backgroundColor = bg;
    foreach (var g in temp) UnityEngine.Object.DestroyImmediate(g); temp.Clear(); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
}
return log.ToString();
