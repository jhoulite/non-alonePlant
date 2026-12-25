using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;

// 模型驗收近照：坐姿、站姿、轉動部件後的坐姿、營火。中性光，看頂點色、描邊、軸心。不存場景。
EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
Func<string, Material> M = n => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Slice/Materials/" + n + ".mat");
Func<string, Vector3, float, string, GameObject> put = (file, pos, yaw, mat) => {
    var g = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Slice/Models/" + file + ".fbx"), pos, Quaternion.Euler(0, yaw, 0));
    foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterial = M(mat); return g;
};
var gr = GameObject.CreatePrimitive(PrimitiveType.Plane); gr.transform.localScale = Vector3.one * 4; gr.GetComponent<Renderer>().sharedMaterial = M("Ground");
put("Stranger_Sit", new Vector3(-2.3f, 0, 0), 150, "Character");
put("Stranger_Stand", new Vector3(-0.8f, 0, 0), 150, "Character");
var moved = put("Stranger_Sit", new Vector3(0.8f, 0, 0), 150, "Character");
Action<string, float> rx = (n, deg) => { var t = moved.GetComponentsInChildren<Transform>().First(x => x.name == n); t.localRotation = Quaternion.Euler(deg, 0, 0) * t.localRotation; };
rx("Head", 25); rx("ArmUpper_L", -70); rx("Body", 8);
put("Campfire", new Vector3(2.4f, 0, 0), 0, "Prop");

var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 0.9f; sun.color = new Color(1f, 0.97f, 0.93f); sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(42, 30, 0);
RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.56f, 0.60f);
var cg = new GameObject("Cam"); var cam = cg.AddComponent<Camera>(); cg.AddComponent<UniversalAdditionalCameraData>();
cam.clearFlags = CameraClearFlags.SolidColor; cam.fieldOfView = 18; cg.transform.rotation = Quaternion.Euler(14, 0, 0); cg.transform.position = new Vector3(0.05f, 0.62f, 0) - cg.transform.forward * 10.5f;
var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 }; rt.Create(); cam.targetTexture = rt; cam.Render();
var p = RenderTexture.active; RenderTexture.active = rt; var t2 = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t2.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); t2.Apply(); RenderTexture.active = p;
File.WriteAllBytes("_交件/截圖/模型驗收_第一批.png", t2.EncodeToPNG());
cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(t2); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
EditorSceneManager.OpenScene("Assets/_Slice/Scenes/CardTable.unity");
return "ok";
