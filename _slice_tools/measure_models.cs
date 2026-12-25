using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;

// 用實際頂點量大小與方向（不用 Renderer.bounds：那是旋轉後外框盒，會偏大）。
var sb = new StringBuilder();
Func<Vector2, Vector3> oct = uv => {
    Vector2 e = uv * 2f - Vector2.one;
    var n = new Vector3(e.x, e.y, 1f - Mathf.Abs(e.x) - Mathf.Abs(e.y));
    if (n.z < 0f) {
        float nx = (1f - Mathf.Abs(n.y)) * (n.x >= 0f ? 1f : -1f);
        float ny = (1f - Mathf.Abs(n.x)) * (n.y >= 0f ? 1f : -1f);
        n.x = nx; n.y = ny;
    }
    return n.normalized;
};

foreach (var name in AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Slice/Models" }).Select(g => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g))).OrderBy(n => n)) {
    var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Slice/Models/" + name + ".fbx");
    var go = UnityEngine.Object.Instantiate(src, Vector3.zero, Quaternion.identity);
    go.hideFlags = HideFlags.HideAndDontSave;
    sb.AppendLine("== " + name);
    Vector3 lo = Vector3.one * 1e9f, hi = -Vector3.one * 1e9f;
    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) {
        var m = mf.sharedMesh; var v = m.vertices;
        Vector3 a = Vector3.one * 1e9f, b = -Vector3.one * 1e9f;
        foreach (var p in v) { var w = mf.transform.TransformPoint(p); a = Vector3.Min(a, w); b = Vector3.Max(b, w); }
        lo = Vector3.Min(lo, a); hi = Vector3.Max(hi, b);

        // 平滑法線：同位置的頂點，解碼後應該指向同一方向；再和「依夾角加權重算的平滑法線」比
        var uv = new List<Vector2>(); m.GetUVs(1, uv);
        var acc = new Dictionary<Vector3Int, Vector3>(); var first = new Dictionary<Vector3Int, Vector3>();
        Func<Vector3, Vector3Int> key = p => Vector3Int.RoundToInt(p * 10000f);
        var t = m.triangles;
        for (int i = 0; i < t.Length; i += 3) {
            for (int k = 0; k < 3; k++) {
                Vector3 p0 = v[t[i + k]], p1 = v[t[i + (k + 1) % 3]], p2 = v[t[i + (k + 2) % 3]];
                var fn = Vector3.Cross(p1 - p0, p2 - p0).normalized * (Vector3.Angle(p1 - p0, p2 - p0) * Mathf.Deg2Rad);
                Vector3 cur; acc.TryGetValue(key(p0), out cur); acc[key(p0)] = cur + fn;
            }
        }
        float splitMax = 0, errSum = 0, errMax = 0; int cnt = 0;
        for (int i = 0; i < v.Length; i++) {
            var n = oct(uv[i]); Vector3 f; var kk = key(v[i]);
            if (first.TryGetValue(kk, out f)) splitMax = Mathf.Max(splitMax, Vector3.Angle(f, n)); else first[kk] = n;
            Vector3 s; if (acc.TryGetValue(kk, out s) && s.sqrMagnitude > 1e-8f) { float e = Vector3.Angle(s, n); errSum += e; errMax = Mathf.Max(errMax, e); cnt++; }
        }
        var tr = mf.transform;
        sb.AppendLine(string.Format("  {0,-11} min{1} max{2} rot{3} scl{4} | same-pos split max={5:0.0} vs recomputed avg={6:0.0} max={7:0.0}",
            mf.name, a.ToString("F2"), b.ToString("F2"), tr.localEulerAngles.ToString("F0"), tr.localScale.ToString("F2"), splitMax, errSum / Mathf.Max(1, cnt), errMax));
    }
    var sz = hi - lo;
    sb.AppendLine(string.Format("  TOTAL width X={0:0.000} height Y={1:0.000} depth Z={2:0.000}  minY={3:0.000}", sz.x, sz.y, sz.z, lo.y));
    var eyes = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Eyes");
    var head = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Head");
    if (eyes != null) {
        sb.AppendLine("  eyes in front of head along: " + (eyes.position - head.position).ToString("F2") + " (expect +Z)");
        var before = eyes.position; head.localRotation = Quaternion.Euler(30, 0, 0) * head.localRotation;
        sb.AppendLine("  head +30X -> eyes move " + (eyes.position - before).ToString("F2") + " (expect down/forward = nod)");
        var arm = go.GetComponentsInChildren<Transform>(true).First(x => x.name == "ArmUpper_L");
        var hold = go.GetComponentsInChildren<Transform>(true).First(x => x.name == "Hold_L");
        before = hold.position; arm.localRotation = Quaternion.Euler(-60, 0, 0) * arm.localRotation;
        sb.AppendLine("  arm -60X -> hand moves " + (hold.position - before).ToString("F2") + " (expect up & forward)");
    }
    UnityEngine.Object.DestroyImmediate(go);
}
return sb.ToString();
