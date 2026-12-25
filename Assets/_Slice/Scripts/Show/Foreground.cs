using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Slice
{
    // 前景的草和枯枝：貼著鏡頭邊角的暗色剪影，不擋火和臉。遠鏡頭、近鏡頭各一組，推鏡時一組滑出、一組滑進。
    // 座標是 1920×1080 的像素（左上起算），左邊的跟著畫面左緣、右邊的跟著右緣，所以寬螢幕也貼邊。
    public sealed class Foreground
    {
        sealed class Clump { public Transform T; public Vector2 Out; public bool Wide; public float Phase, Edge; }
        readonly Camera cam; readonly JToken cfg; readonly List<Clump> clumps = new List<Clump>(); readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock(); readonly Transform root; const float Depth = 1.2f; float px;

        public Foreground(Camera cam, Material mat, JToken cfg)
        {
            this.cam = cam; this.cfg = cfg; root = new GameObject("Foreground").transform; root.SetParent(cam.transform, false); px = 2 * Depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 1080;
            foreach (bool wide in new[] { true, false })
            {
                float k = wide ? 0.82f : 1.1f; int seed = wide ? 3 : 11;
                Add(wide, mat, "TwigLeft", 0, new Vector2(-1, 0), new Vector2(-30, wide ? 640 : 700), m => Twig(m, 63, 340 * k, 23 * k, seed));
                Add(wide, mat, "TwigRight", 1920, new Vector2(1, 0), new Vector2(wide ? 1950 : 1958, wide ? 520 : 610), m => Twig(m, wide ? 114 : 103, 340 * k, 21 * k, seed + 1));
                Add(wide, mat, "GrassBottom", 0, new Vector2(0, -1), new Vector2(wide ? 330 : 370, 1092), m => Grass(m, wide ? 230 : 290, 118, seed + 2));
            }
        }
        void Add(bool wide, Material mat, string name, float edge, Vector2 outward, Vector2 at, System.Action<Shape> draw)
        {
            var s = new Shape(); draw(s); var g = new GameObject(name + (wide ? "_Far" : "_Near"), typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(root, false); g.transform.localScale = Vector3.one * px; g.GetComponent<MeshFilter>().sharedMesh = s.Mesh(name); var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.sortingOrder = 10;
            clumps.Add(new Clump { T = g.transform, Out = outward, Wide = wide, Phase = clumps.Count * 1.7f, Edge = edge }); at0.Add(at);
        }
        readonly List<Vector2> at0 = new List<Vector2>();

        // 枯枝：一根主幹加幾根岔枝。角度 0 向右、90 向上
        static void Twig(Shape s, float angle, float length, float width, int seed)
        {
            var rng = new System.Random(seed); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); var p = Vector2.zero; float a = angle; int n = 6;
            for (int i = 0; i < n; i++)
            {
                float w0 = width * (1 - i / (float)n * 0.8f), w1 = width * (1 - (i + 1) / (float)n * 0.8f); var q = p + Dir(a) * (length / n); s.Limb(p, q, w0, w1);
                if (i > 0) { float side = (i % 2 == 0 ? 1 : -1) * R(32, 52), len = length * R(0.18f, 0.32f) * (1 - i * 0.09f); var b = q + Dir(a + side) * len; s.Limb(q, b, w1 * 0.6f, w1 * 0.28f); if (i < 4) s.Limb(Vector2.Lerp(q, b, 0.55f), Vector2.Lerp(q, b, 0.55f) + Dir(a + side * 0.2f) * len * 0.45f, w1 * 0.4f, w1 * 0.18f); }
                p = q; a += R(-13, 13);
            }
        }
        // 草叢：從底邊往上長的彎葉
        static void Grass(Shape s, float spread, float height, int seed)
        {
            var rng = new System.Random(seed); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); const int n = 17;
            for (int i = 0; i < n; i++) { float u = i / (n - 1f) * 2 - 1, h = height * R(0.55f, 1) * (1 - 0.35f * u * u), a = 90 - u * 26 + R(-9, 9), bend = -u * 26 + R(-10, 10); var p = new Vector2(u * spread / 2 + R(-6, 6), 0); float w = R(8, 12); for (int k = 0; k < 4; k++) { var q = p + Dir(a) * (h / 4); s.Limb(p, q, w * (1 - k / 4f), w * (1 - (k + 1) / 4f)); p = q; a += bend / 3; } }
        }
        static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        sealed class Shape
        {
            readonly List<Vector3> v = new List<Vector3>(); readonly List<int> t = new List<int>();
            public void Limb(Vector2 a, Vector2 b, float wa, float wb) { var n = (b - a).normalized; n = new Vector2(-n.y, n.x); int i = v.Count; v.Add(a + n * wa / 2); v.Add(a - n * wa / 2); v.Add(b + n * wb / 2); v.Add(b - n * wb / 2); t.AddRange(new[] { i, i + 1, i + 2, i + 1, i + 3, i + 2 }); }
            public Mesh Mesh(string name) { var m = new Mesh { name = name }; m.SetVertices(v); m.SetTriangles(t, 0); m.SetUVs(0, new Vector2[v.Count]); m.RecalculateBounds(); return m; }
        }

        public void Tick(float frameHeightM, float dark, float dt)
        {
            float wide = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.6f, 4.6f, frameHeightM)), half = 540 * cam.aspect; mpb.SetTexture("_BaseMap", Texture2D.whiteTexture); mpb.SetColor("_BaseColor", Color.Lerp(cfg["duskLinear"].Linear().linear, cfg["nightLinear"].Linear().linear, dark).gamma);
            for (int i = 0; i < clumps.Count; i++)
            {
                var c = clumps[i]; float on = c.Wide ? wide : 1 - wide; c.T.gameObject.SetActive(on > 0.01f); if (on <= 0.01f) continue; var p = at0[i] + new Vector2(c.Out.x, -c.Out.y) * ((1 - on) * 340);
                float x = c.Out.x > 0 ? half - (c.Edge - p.x) : -half + p.x; c.T.localPosition = new Vector3(x, 540 - p.y, 0) * px + Vector3.forward * Depth; float sway = Motion.Reduce ? 0 : 1.1f * Mathf.Sin((float)SliceClock.Now * 0.8f + c.Phase); c.T.localRotation = Quaternion.Euler(0, 0, sway); c.T.GetComponent<Renderer>().SetPropertyBlock(mpb);
            }
        }
    }
}
