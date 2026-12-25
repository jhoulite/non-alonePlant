using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;

// 匯入 _交件/模型/ 的 FBX 並列出部件、頂點色、UV1。
// 來源：_交件/模型/   目的：Assets/_Slice/Models/

string projRoot = Directory.GetParent(Application.dataPath).FullName;
string srcDir = Path.Combine(projRoot, "_交件", "模型");
string dstRel = "Assets/_Slice/Models";
string dstAbs = Path.Combine(projRoot, "Assets", "_Slice", "Models");
Directory.CreateDirectory(dstAbs);

// 只匯入 Assets 裡還沒有、或交件比較新的檔
string[] fbxNames = Directory.GetFiles(srcDir, "*.fbx").Select(Path.GetFileName).Where(n => { var d = Path.Combine(dstAbs, n); return !File.Exists(d) || File.GetLastWriteTimeUtc(Path.Combine(srcDir, n)) > File.GetLastWriteTimeUtc(d); }).OrderBy(n => n).ToArray();
var sb = new StringBuilder();

// 八面體解碼（port 自讀我的 HLSL）
Func<Vector2, Vector3> decodeOct = uv => {
    Vector2 e = uv * 2f - Vector2.one;
    Vector3 n = new Vector3(e.x, e.y, 1f - Mathf.Abs(e.x) - Mathf.Abs(e.y));
    if (n.z < 0f) {
        float nx = (1f - Mathf.Abs(n.y)) * (n.x >= 0f ? 1f : -1f);
        float ny = (1f - Mathf.Abs(n.x)) * (n.y >= 0f ? 1f : -1f);
        n.x = nx; n.y = ny;
    }
    return n.normalized;
};

foreach (var name in fbxNames) {
    sb.AppendLine("==== " + name + " ====");
    try {
        string src = Path.Combine(srcDir, name);
        string dst = Path.Combine(dstAbs, name);
        string dstAssetPath = dstRel + "/" + name;
        if (!File.Exists(src)) { sb.AppendLine("  來源不存在：" + src); continue; }
        File.Copy(src, dst, true);
        AssetDatabase.ImportAsset(dstAssetPath, ImportAssetOptions.ForceUpdate);

        var imp = AssetImporter.GetAtPath(dstAssetPath) as ModelImporter;
        if (imp != null) {
            imp.importNormals = ModelImporterNormals.Import;      // 讀我：Normals=Import
            imp.generateSecondaryUV = false;                      // 讀我：別產生 lightmap UV（會蓋掉 UV1）
            imp.importBlendShapes = false;
            imp.importAnimation = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.weldVertices = false;                             // 保留頂點（別合併，免得動到 UV1/色）
            imp.SaveAndReimport();
            sb.AppendLine("  importer: Normals=Import, generateSecondaryUV=false, weldVertices=false（已套用重匯入）");
        } else {
            sb.AppendLine("  警告：取不到 ModelImporter");
        }

        var root = AssetDatabase.LoadAssetAtPath<GameObject>(dstAssetPath);
        if (root == null) { sb.AppendLine("  匯入後載不到 prefab"); continue; }

        // 階層 + 軸心（各 transform 的 localPosition）
        var xforms = root.GetComponentsInChildren<Transform>(true);
        sb.AppendLine("  部件數(含根)=" + xforms.Length);
        foreach (var t in xforms) {
            var lp = t.localPosition;
            sb.AppendLine(string.Format("   - {0,-14} localPos=({1:0.###},{2:0.###},{3:0.###})", t.name, lp.x, lp.y, lp.z));
        }

        // 合併 bounds（大小/方向）
        var rends = root.GetComponentsInChildren<Renderer>(true);
        if (rends.Length > 0) {
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            sb.AppendLine(string.Format("  bounds size=({0:0.###},{1:0.###},{2:0.###}) center=({3:0.###},{4:0.###},{5:0.###})  高={1:0.###}m",
                b.size.x, b.size.y, b.size.z, b.center.x, b.center.y, b.center.z));
        }

        // 逐 mesh：頂點色 + UV1
        var mfs = root.GetComponentsInChildren<MeshFilter>(true);
        foreach (var mf in mfs) {
            var m = mf.sharedMesh; if (m == null) continue;
            var cols = m.colors;        // 頂點色
            var uv2 = new System.Collections.Generic.List<Vector2>(); m.GetUVs(1, uv2); // TEXCOORD1
            var nrm = m.normals;
            string colInfo;
            if (cols != null && cols.Length > 0) {
                var c0 = cols[0];
                float aMin = cols.Min(c => c.a), aMax = cols.Max(c => c.a);
                colInfo = string.Format("有色({0}) 樣本RGBA=({1:0.##},{2:0.##},{3:0.##},{4:0.##}) A範圍[{5:0.##},{6:0.##}]",
                    cols.Length, c0.r, c0.g, c0.b, c0.a, aMin, aMax);
            } else colInfo = "無頂點色";
            string uvInfo;
            if (uv2.Count == m.vertexCount && nrm.Length == m.vertexCount && m.vertexCount > 0) {
                float magSum = 0, angSum = 0, angMax = 0; int sampleN = Mathf.Min(m.vertexCount, 300);
                for (int i = 0; i < sampleN; i++) {
                    var dn = decodeOct(uv2[i]);
                    magSum += dn.magnitude;
                    float ang = Vector3.Angle(dn, nrm[i]);
                    angSum += ang; if (ang > angMax) angMax = ang;
                }
                uvInfo = string.Format("UV1有({0}) 解碼|n|均={1:0.###} vs硬法線角度均={2:0.#}°max={3:0.#}°(硬邊大屬正常)",
                    uv2.Count, magSum / sampleN, angSum / sampleN, angMax);
            } else uvInfo = "UV1缺或數量不符(uv2=" + uv2.Count + ",verts=" + m.vertexCount + ")";
            sb.AppendLine("  mesh[" + mf.transform.name + "] tris=" + (m.triangles.Length/3) + " " + colInfo + " | " + uvInfo);
        }
    } catch (Exception ex) {
        sb.AppendLine("  例外：" + ex.Message);
    }
}
AssetDatabase.Refresh();
return sb.ToString();
