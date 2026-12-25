using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;

// 模型驗收近照。中性光，看頂點色、描邊、軸心、牌面方向。不存場景。
AssetDatabase.Refresh();
Func<string, Material> M = n => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Slice/Materials/" + n + ".mat");
Func<string, Vector3, float, string, GameObject> put = (file, pos, yaw, mat) => {
    var g = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Slice/Models/" + file + ".fbx"), pos, Quaternion.Euler(0, yaw, 0));
    foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => M(mat)).ToArray(); return g;
};
Action<string, float, float, Vector3, Action> shoot = (file, pitch, frameH, center, fill) => {
    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    var gr = GameObject.CreatePrimitive(PrimitiveType.Plane); gr.transform.localScale = Vector3.one * 4; gr.GetComponent<Renderer>().sharedMaterial = M("Ground"); fill();
    var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 0.9f; sun.color = new Color(1f, 0.97f, 0.93f); sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(42, 30, 0);
    RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.56f, 0.60f);
    var cg = new GameObject("Cam"); var cam = cg.AddComponent<Camera>(); cg.AddComponent<UniversalAdditionalCameraData>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.fieldOfView = 18;
    cg.transform.rotation = Quaternion.Euler(pitch, 0, 0); cg.transform.position = center - cg.transform.forward * (frameH / (2 * Mathf.Tan(9 * Mathf.Deg2Rad)));
    var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 }; rt.Create(); cam.targetTexture = rt; cam.Render();
    var p = RenderTexture.active; RenderTexture.active = rt; var t2 = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t2.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); t2.Apply(); RenderTexture.active = p;
    File.WriteAllBytes("_交件/截圖/" + file + ".png", t2.EncodeToPNG()); cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(t2); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
};

shoot("模型驗收_第二批_爺爺玩家", 14, 3.2f, new Vector3(0, 0.72f, 0), () => {
    put("Grandpa_Sit", new Vector3(-2.15f, 0, 0), 150, "Character"); put("Grandpa_Stand", new Vector3(-0.75f, 0, 0), 150, "Character");
    put("Player_Sit", new Vector3(0.75f, 0, 0), 205, "Character"); put("Player_Stand", new Vector3(2.15f, 0, 0), 150, "Character");
});
shoot("模型驗收_第三批_道具", 24, 1.5f, new Vector3(0, 0.16f, 0), () => {
    put("Pot", new Vector3(-0.95f, 0, 0.3f), 0, "Prop"); put("Bowl", new Vector3(-0.42f, 0, 0.3f), 0, "Prop"); put("Tomato", new Vector3(-0.1f, 0, 0.3f), 0, "Prop"); put("Chili", new Vector3(0.28f, 0, 0.3f), 0, "Prop");
    put("Log_Single", new Vector3(0.65f, 0.045f, 0.3f), 60, "Prop"); put("Keepsake", new Vector3(1.0f, 0, 0.3f), 0, "Prop");
    put("Grass_A", new Vector3(-1.05f, 0, -0.3f), 0, "Character"); put("Grass_B", new Vector3(-0.7f, 0, -0.3f), 0, "Character"); put("DryTwig_A", new Vector3(-0.32f, 0, -0.3f), 0, "Character"); put("DryTwig_B", new Vector3(0.08f, 0, -0.3f), 0, "Character");
    float x = 0.42f;
    foreach (var face in new[] { "card_corner_2_chili", "card_large_6_fish", null }) {
        var g = put("Card", new Vector3(x, 0.12f, -0.3f), face == null ? 0 : 180, "Prop"); x += 0.24f; var r = g.GetComponentInChildren<Renderer>();
        var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Slice/Models/Card.fbx").GetComponentInChildren<Renderer>().sharedMaterials.Select(m => m.name).ToArray();
        r.sharedMaterials = src.Select(n => { if (n.StartsWith("M_Shared")) return M("Prop"); var m = new Material(M("CardBack")); m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Slice/Textures/" + (n.StartsWith("CardFace") ? face ?? "card_corner_2_chili" : "card_back") + ".png")); return m; }).ToArray();
    }
});
EditorSceneManager.OpenScene("Assets/_Slice/Scenes/CardTable.unity");
return "ok";
