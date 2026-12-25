using System;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;

// 建三人牌桌場景。數字全部讀 Assets/_Slice/greybox_layout.json 的 scene 段。
// 材質一律存成檔案，並在開新場景「之後」才載入：開新場景會清掉沒存檔的材質（先前整張洋紅的原因）。

AssetDatabase.Refresh();
var log = new StringBuilder();
var cfg = JObject.Parse(File.ReadAllText("Assets/_Slice/greybox_layout.json"));
var sc = (JObject)cfg["scene"];
Func<JToken, Vector3> v3 = t => new Vector3((float)t[0], (float)t[1], (float)t[2]);
Func<float, float, float, Color> linear = (r, g, b) => new Color(r, g, b).gamma;   // 規格寫的是線性值

foreach (var d in new[] { "Materials", "Scenes" })
    if (!AssetDatabase.IsValidFolder("Assets/_Slice/" + d)) AssetDatabase.CreateFolder("Assets/_Slice", d);

var toon = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Slice/Shaders/SliceToon.shader");
if (ShaderUtil.ShaderHasError(toon))
    return "SHADER ERROR\n" + string.Join("\n", ShaderUtil.GetShaderMessages(toon).Select(m => m.line + ": " + m.message + " " + m.messageDetails));

foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Slice/Textures" })) {
    var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g));
    if (ti.alphaIsTransparency && ti.wrapMode == TextureWrapMode.Clamp && ti.textureCompression == TextureImporterCompression.Uncompressed) continue;
    ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.npotScale = TextureImporterNPOTScale.None;
    ti.filterMode = FilterMode.Trilinear; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport();
}

Action<string, Shader, Action<Material>> mat = (name, shader, set) => {
    var path = "Assets/_Slice/Materials/" + name + ".mat";
    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
    if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
    m.shader = shader; set(m); EditorUtility.SetDirty(m);
};
var lit = Shader.Find("Universal Render Pipeline/Lit"); var unlit = Shader.Find("Universal Render Pipeline/Unlit");
Color ground; ColorUtility.TryParseHtmlString("#CFC6BA", out ground);
mat("Character", toon, m => { m.SetFloat("_OutlineWidth", 2.5f); m.SetShaderPassEnabled("SRPDefaultUnlit", true); });
mat("Prop", toon, m => m.SetShaderPassEnabled("SRPDefaultUnlit", false));
mat("Ground", lit, m => { m.SetColor("_BaseColor", ground); m.SetFloat("_Smoothness", 0f); });
mat("Pot", lit, m => { m.SetColor("_BaseColor", new Color(0.36f, 0.35f, 0.36f)); m.SetFloat("_Smoothness", 0.25f); });
mat("PileCard", lit, m => { m.SetColor("_BaseColor", new Color(0.34f, 0.36f, 0.40f)); m.SetFloat("_Smoothness", 0f); });
mat("CardBack", unlit, m => {
    m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Slice/Textures/card_back.png"));
    m.SetColor("_BaseColor", new Color(0.86f, 0.84f, 0.82f));
    m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)RenderQueue.AlphaTest;
});
AssetDatabase.SaveAssets();

var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
Func<string, Material> M = n => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Slice/Materials/" + n + ".mat");
Action<GameObject, string> paint = (g, n) => { foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = M(n); };
Func<PrimitiveType, string, string, Transform, GameObject> prim = (t, name, m, parent) => {
    var g = GameObject.CreatePrimitive(t); g.name = name; UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
    if (parent != null) g.transform.SetParent(parent, false); paint(g, m); return g;
};

var gr = prim(PrimitiveType.Plane, "Ground", "Ground", null); gr.transform.localScale = new Vector3(6, 1, 6);

Func<string, string, Vector3, string, GameObject> model = (file, name, pos, m) => {
    var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Slice/Models/" + file + ".fbx"));
    g.name = name; g.transform.position = pos; paint(g, m); return g;
};
model("Campfire", "Campfire", v3(sc["campfire"]), "Prop");

// 三個座位先都用陌生人 ② 的坐姿替身；爺爺 ④、玩家 ③ 還沒交件
foreach (var s in new[] { "player", "stranger", "grandpa" }) {
    var p = v3(sc["seats"][s]["pos"]); var look = v3(sc["seats"][s]["lookAt"]) - p; look.y = 0;
    model("Stranger_Sit", "Seat_" + s, p, "Character").transform.rotation = Quaternion.LookRotation(look);
}

// 鍋（方塊圓柱代替）
var pot = new GameObject("Pot"); pot.transform.position = v3(sc["pot"]);
var body = prim(PrimitiveType.Cylinder, "PotBody", "Pot", pot.transform); body.transform.localScale = new Vector3(0.42f, 0.11f, 0.42f); body.transform.localPosition = new Vector3(0, 0.13f, 0);
foreach (var x in new[] { -0.25f, 0.25f }) { var h = prim(PrimitiveType.Cube, "PotEar", "Pot", pot.transform); h.transform.localScale = new Vector3(0.1f, 0.03f, 0.1f); h.transform.localPosition = new Vector3(x, 0.19f, 0); }

// 收走的成對牌（牌堆）
var pile = new GameObject("CardPile"); pile.transform.position = v3(sc["pile"]);
for (int i = 0; i < 6; i++) {
    var c = prim(PrimitiveType.Cube, "PileCard", "PileCard", pile.transform);
    c.transform.localScale = new Vector3(0.2f, 0.012f, 0.3f); c.transform.localPosition = new Vector3(0.006f * (i % 3 - 1), 0.007f + i * 0.0125f, 0.005f * (i % 2));
    c.transform.localRotation = Quaternion.Euler(0, 20 + 4 * ((i * 7) % 5 - 2), 0);
}

// 鏡頭：角度固定，只用 frameHeightM 推近
var cc = sc["camera"]; float el = (float)cc["elevationDeg"], az = (float)cc["azimuthDeg"], fov = (float)cc["verticalFovDeg"], fh = (float)cc["frameHeightM"];
var camGO = new GameObject("CaptureCam"); var cam = camGO.AddComponent<Camera>(); var cd = camGO.AddComponent<UniversalAdditionalCameraData>();
camGO.tag = "MainCamera"; cam.fieldOfView = fov; cam.nearClipPlane = 0.3f; cam.farClipPlane = 60f; cam.clearFlags = CameraClearFlags.SolidColor;
cam.backgroundColor = linear(0.02f, 0.025f, 0.05f); cd.renderPostProcessing = false; cd.renderShadows = true;
var rot = Quaternion.Euler(el, -az, 0); float dist = fh / (2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
camGO.transform.rotation = rot; camGO.transform.position = v3(cc["target"]) - rot * Vector3.forward * dist;

// 牌扇：面向鏡頭的平面，大小用「畫面高的 %」換算成公尺
Action<string, string> fan = (key, seat) => {
    var f = sc[key]; var st = GameObject.Find("Seat_" + seat).transform;
    var c0 = st.position + st.forward * (float)f["forward"] + Vector3.up * (float)f["up"];
    // 沿視線往鏡頭移：畫面位置不變，但不會被身體擋住；再依畫面高的 % 微調位置
    var toCam = (camGO.transform.position - c0).normalized; c0 += toCam * (float)f["towardCameraM"];
    float depth = Vector3.Dot(c0 - camGO.transform.position, rot * Vector3.forward);
    float mPerH = 2f * depth * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) / 100f;
    c0 += rot * new Vector3((float)f["screenOffsetH"][0] * mPerH, -(float)f["screenOffsetH"][1] * mPerH, 0);
    int n = (int)f["count"]; var root = new GameObject("Fan_" + seat); root.transform.SetPositionAndRotation(c0, rot);
    for (int i = 0; i < n; i++) {
        float t = i - (n - 1) * 0.5f, a = (float)f["perCardDeg"];
        var q = prim(PrimitiveType.Quad, "Back", "CardBack", root.transform); q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        q.transform.localScale = new Vector3((float)f["cardWidthH"] * mPerH, (float)f["cardHeightH"] * mPerH, 1);
        q.transform.localPosition = new Vector3(t * (float)f["exposeH"] * mPerH, -t * t * (float)f["exposeH"] * mPerH * a * Mathf.Deg2Rad * 0.5f, -0.006f * i);
        q.transform.localRotation = Quaternion.Euler(0, 0, -t * a);
    }
};
fan("strangerFan", "stranger"); fan("grandpaFan", "grandpa");

// 光線：作者認可的夜晚段，背光處稍微提亮（強度用眼睛對，未定稿）
var L = sc["light"]; Func<JToken, Color> lin = t => linear((float)t[0], (float)t[1], (float)t[2]);
var fire = new GameObject("FireLight").AddComponent<Light>(); fire.transform.position = v3(sc["campfire"]) + new Vector3(0, (float)L["fire"]["heightM"], 0);
fire.type = LightType.Point; fire.color = lin(L["fire"]["colorLinear"]); fire.intensity = (float)L["fire"]["intensity"]; fire.range = (float)L["fire"]["range"];
var moon = new GameObject("Moon").AddComponent<Light>(); moon.type = LightType.Directional; moon.color = lin(L["moon"]["colorLinear"]); moon.intensity = (float)L["moon"]["intensity"]; moon.shadows = LightShadows.Soft;
moon.transform.rotation = Quaternion.Euler((float)L["moon"]["elevationDeg"], 35, 0);
RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = lin(L["ambientLinear"]);
RenderSettings.fog = false; RenderSettings.sun = moon;

EditorSceneManager.SaveScene(scene, "Assets/_Slice/Scenes/CardTable.unity");
int nullMats = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include).Count(r => r.sharedMaterial == null);
log.AppendLine("scene saved; renderers without material=" + nullMats + " camera distance=" + dist.ToString("0.00") + "m");
return log.ToString();
