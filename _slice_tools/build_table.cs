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
// 這裡只放不會動的東西；姿勢與牌扇依「輪到誰」由 shoot_table.cs 擺。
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
mat("Character", toon, m => { m.SetFloat("_OutlineWidth", 2.5f); m.SetShaderPassEnabled("SRPDefaultUnlit", true); m.SetShaderPassEnabled("UniversalForwardOnly", false); });
mat("CharacterHand", toon, m => { m.SetFloat("_OutlineWidth", 2.5f); m.SetFloat("_HandY", -0.2f); m.SetShaderPassEnabled("SRPDefaultUnlit", true); m.SetShaderPassEnabled("UniversalForwardOnly", true); });
mat("Prop", toon, m => { m.SetShaderPassEnabled("SRPDefaultUnlit", false); m.SetShaderPassEnabled("UniversalForwardOnly", false); });
mat("Ground", Shader.Find("Slice/Ground"), m => { m.SetColor("_BaseColor", ground); m.SetFloat("_GetsShadow", 1f); });
mat("SeatStone", toon, m => { m.SetColor("_BaseColor", new Color(0.45f, 0.45f, 0.48f)); m.SetShaderPassEnabled("SRPDefaultUnlit", false); m.SetShaderPassEnabled("UniversalForwardOnly", false); });   // 壓暗，才不會和地面糊在一起
mat("Pot", toon, m => { m.SetColor("_BaseColor", new Color(1.6f, 1.55f, 1.5f)); m.SetShaderPassEnabled("SRPDefaultUnlit", false); m.SetShaderPassEnabled("UniversalForwardOnly", false); });   // 底色調淺，暗處也認得出是鍋
mat("PileCard", unlit, m => m.SetColor("_BaseColor", new Color(0.70f, 0.66f, 0.60f)));   // 牌的淺色邊
mat("PileGap", unlit, m => m.SetColor("_BaseColor", new Color(0.27f, 0.25f, 0.25f)));     // 牌與牌之間的深色縫
var backShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Slice/Shaders/SliceCardBack.shader");
if (ShaderUtil.ShaderHasError(backShader)) return "SHADER ERROR card back";
mat("CardBack", backShader, m => {
    m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Slice/Textures/card_back.png"));
    m.SetColor("_BaseColor", new Color(0.90f, 0.87f, 0.84f));
    m.shaderKeywords = new string[0]; m.renderQueue = -1;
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

// 陌生人 ②、爺爺 ④、玩家 ③ v3（都是切片替身，不是角色定稿）
foreach (var s in new[] { "player", "stranger", "grandpa" }) {
    var p = v3(sc["seats"][s]["pos"]); var look = v3(sc["seats"][s]["lookAt"]) - p; look.y = 0;
    model((string)sc["seats"][s]["model"], "Seat_" + s, p, "Character").transform.rotation = Quaternion.LookRotation(look);
    var under = sc["seats"][s]["under"]; if (under == null) continue;   // 坐墊／石頭往下埋一點，腳才不會浮
    model((string)under["model"], "Under_" + s, p + Vector3.up * (float)under["y"], (string)under["mat"]).transform.rotation = Quaternion.LookRotation(look);
}

var pot = model("Pot", "Pot", v3(sc["pot"]), "Prop"); pot.transform.rotation = Quaternion.Euler(0, (float)sc["potYawDeg"], 0);
paint(pot.GetComponentsInChildren<Transform>().First(t => t.name == "PotBody").gameObject, "Pot");

// 收走的成對牌（牌堆）
var pile = new GameObject("CardPile"); pile.transform.position = v3(sc["pile"]);
for (int i = 0; i < 6; i++) {
    var c = prim(PrimitiveType.Cube, "PileCard", i % 2 == 0 ? "PileGap" : "PileCard", pile.transform);
    c.transform.localScale = new Vector3(0.2f, 0.012f, 0.3f); c.transform.localPosition = new Vector3(0.006f * (i % 3 - 1), 0.007f + i * 0.0125f, 0.005f * (i % 2));
    c.transform.localRotation = Quaternion.Euler(0, (float)sc["pileYawDeg"] + 4 * ((i * 7) % 5 - 2), 0);
    if (i < 5) continue;
    var q = prim(PrimitiveType.Quad, "PileTop", "CardBack", pile.transform); q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;   // 最上面那張看得到牌背
    q.transform.localScale = new Vector3(0.2f, 0.3f, 1); q.transform.localPosition = c.transform.localPosition + Vector3.up * 0.0075f;
    q.transform.localRotation = c.transform.localRotation * Quaternion.Euler(90, 0, 0);
}

// 鏡頭：角度固定，只用 frameHeightM 推近
var cc = sc["camera"]; float el = (float)cc["elevationDeg"], az = (float)cc["azimuthDeg"], fov = (float)cc["verticalFovDeg"], fh = (float)cc["frameHeightM"];
var camGO = new GameObject("CaptureCam"); var cam = camGO.AddComponent<Camera>(); var cd = camGO.AddComponent<UniversalAdditionalCameraData>();
camGO.tag = "MainCamera"; cam.fieldOfView = fov; cam.nearClipPlane = 0.3f; cam.farClipPlane = 60f; cam.clearFlags = CameraClearFlags.SolidColor;
cam.backgroundColor = linear(0.02f, 0.025f, 0.05f); cd.renderPostProcessing = false; cd.renderShadows = true;
var rot = Quaternion.Euler(el, -az, 0); float dist = fh / (2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
camGO.transform.rotation = rot; camGO.transform.position = v3(cc["target"]) - rot * Vector3.forward * dist;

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
