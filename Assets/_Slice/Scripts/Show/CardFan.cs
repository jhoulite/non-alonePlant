using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Slice
{
    // 對手手上的牌：只有牌背和張數，沒有任何牌的身分。大小用畫面高的 % 換算（greybox_layout.scene.fans）。
    public sealed class CardFan
    {
        readonly JToken openCfg, closedCfg; readonly Transform root; readonly List<Transform> quads = new List<Transform>(); readonly List<float> lift = new List<float>(), edgeW = new List<float>(); readonly List<Transform> edges = new List<Transform>(); readonly Material mat; readonly float allH, pickH; readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock(); static readonly Color Cream = new Color32(0xFA, 0xF2, 0xE0, 0xFF);
        public int Raised = -1, Lifted = -1; public float Open, Rise; public bool Bob, Edge, EdgeWide; float open, shown, edgeA;      // Raised：正被選或被抽的那張；Lifted：自己慢慢抬高的；Rise：整排一起升多少；Edge：牌要從這裡被抽走
       
        float w, h, m = 1, rb, upH, a = 1;

        public CardFan(string name, JToken fans, Material back, JToken edge) { openCfg = fans["open"]; closedCfg = fans["closed"]; mat = back; allH = (float)edge["allH"]; pickH = (float)edge["pickH"]; root = new GameObject("Fan_" + name).transform; }
        public int Count => quads.Count;
        public void SetCount(int n)
        {
            while (quads.Count > n) RemoveAt(quads.Count - 1);
            while (quads.Count < n)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "Back"; Stage.Kill(q.GetComponent<Collider>()); q.transform.SetParent(root, false); var r = q.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; quads.Add(q.transform); lift.Add(0);
                var e = Stage.Quad("Edge", mat); e.SetParent(q.transform, false); e.localPosition = new Vector3(0, 0, 0.003f); e.gameObject.SetActive(false); mpb.SetFloat("_Solid", 1); mpb.SetColor("_BaseColor", Cream); e.GetComponent<Renderer>().SetPropertyBlock(mpb); edges.Add(e); edgeW.Add(0);
            }
        }
        public void RemoveAt(int i) { Stage.Kill(quads[i].gameObject); quads.RemoveAt(i); lift.RemoveAt(i); edges.RemoveAt(i); edgeW.RemoveAt(i); Raised = Lifted = -1; }
        public bool EdgeOn => edgeA > 0.5f; public float EdgeWidth(int i) => edgeW[i]; public float LiftOf(int i) => lift[i];
        // 整排牌沒抬起時佔的範圍（H，以 Center 為原點、y 往上）
        public Rect Box { get { if (Count == 0) return default; float x0 = 99, x1 = -99, y0 = 99, y1 = -99; for (int i = 0; i < Count; i++) { float t = (i - (Count - 1) * 0.5f) * a, r = rb + h * 0.5f; var at = new Vector2(Mathf.Sin(t * Mathf.Deg2Rad) * r, Mathf.Cos(t * Mathf.Deg2Rad) * r - rb - upH); foreach (float sx in new[] { -0.5f, 0.5f }) foreach (float sy in new[] { -0.5f, 0.5f }) { var c = at + (Vector2)(Quaternion.Euler(0, 0, -t) * new Vector3(sx * w, sy * h)); x0 = Mathf.Min(x0, c.x); x1 = Mathf.Max(x1, c.x); y0 = Mathf.Min(y0, c.y); y1 = Mathf.Max(y1, c.y); } } return Rect.MinMaxRect(x0, y0, x1, y1); } }
        public void Show(bool on) => root.gameObject.SetActive(on);

        public void Tick(Camera cam, Vector3 hand, float dt)
        {
            open = Mathf.Lerp(open, Open, Ease.Follow(5, dt)); shown = Mathf.Lerp(shown, quads.Count, Ease.Follow(6, dt)); float L(string k) => Mathf.Lerp((float)closedCfg[k], (float)openCfg[k], open);
            var rot = cam.transform.rotation; var pos = hand + (cam.transform.position - hand).normalized * L("towardCameraM"); m = 2f * Vector3.Dot(pos - cam.transform.position, rot * Vector3.forward) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 100f;
            a = L("perCardDeg"); w = L("cardWidthH"); h = L("cardHeightH"); rb = L("exposeBottomH") / (2f * Mathf.Sin(a * 0.5f * Mathf.Deg2Rad)); upH = L("handUpH"); root.SetPositionAndRotation(pos, rot);
            edgeA = Mathf.MoveTowards(edgeA, Edge ? 1 : 0, dt / 0.3f);
            for (int i = 0; i < quads.Count; i++)
            {
                float bob = !Bob ? 0 : Motion.Reduce ? 0.8f : 0.8f * (1 + Mathf.Sin((float)SliceClock.Now * 3.2f)); lift[i] = Mathf.Lerp(lift[i], (i == Raised || i == Lifted ? (float)openCfg["liftH"] : 0) + bob + Rise, Ease.Follow(i == Lifted && i != Raised ? 3 : 14, dt));      // 提示時全部一起起伏
                float t = (i - (quads.Count - 1) * 0.5f) * a, r = rb + h * 0.5f + lift[i]; var q = quads[i];
                q.localScale = new Vector3(w * m, h * m, 1); q.localRotation = Quaternion.Euler(0, 0, -t); q.localPosition = new Vector3(Mathf.Sin(t * Mathf.Deg2Rad) * r * m, (Mathf.Cos(t * Mathf.Deg2Rad) * r - rb - upH) * m, -0.006f * i);
                edgeW[i] = Mathf.Lerp(edgeW[i], i == Raised || EdgeWide ? pickH : allH, Ease.Follow(14, dt)); var e = edges[i]; bool lit = edgeA > 0.001f; if (e.gameObject.activeSelf != lit) e.gameObject.SetActive(lit); if (!lit) continue; e.localScale = new Vector3(1 + 2 * edgeW[i] * edgeA / w, 1 + 2 * edgeW[i] * edgeA / h, 1);      // 亮邊從 0 長到定寬
            }
        }
        bool Inside(int i, float lifted, Vector2 at, float margin = 0)
        {
            float t = (i - (quads.Count - 1) * 0.5f) * a, r = rb + h * 0.5f + lifted; var l = Quaternion.Euler(0, 0, t) * (Vector3)(at - new Vector2(Mathf.Sin(t * Mathf.Deg2Rad) * r, Mathf.Cos(t * Mathf.Deg2Rad) * r - rb - upH)); return Mathf.Abs(l.x) <= w * 0.5f + margin && Mathf.Abs(l.y) <= h * 0.5f + margin;
        }
        // 畫面座標（0–1，左下起算）點到第幾張；右邊的牌壓在左邊上面。
        // 一律用沒抬起時的位置判定，所以牌抬起後停在原處再點，還是同一張，也不會上下跳。
        // margin：按住滑動時，離整排牌的外緣多遠才算滑開（H）
        public int HitTest(Camera cam, Vector2 viewport, float margin = 0)
        {
            var ray = cam.ViewportPointToRay(viewport); var plane = new Plane(root.forward, root.position); if (!plane.Raycast(ray, out float d)) return -1; var p = ray.GetPoint(d);
            var at = (Vector2)root.InverseTransformPoint(p) / m; int rest = -1; for (int i = quads.Count - 1; i >= 0 && rest < 0; i--) if (Inside(i, 0, at)) rest = i;
            if (Raised >= 0 && Raised < quads.Count && rest < Raised && Inside(Raised, lift[Raised], at)) return Raised;      // 抬起後露出來的部分也算
            if (rest < 0 && margin > 0) for (int i = quads.Count - 1; i >= 0 && rest < 0; i--) if (Inside(i, 0, at, margin)) rest = i;
            return rest;
        }
        public Transform Card(int i) => quads[Mathf.Clamp(i, 0, quads.Count - 1)];
        public Vector3 Center => root.position;
        public Vector3 VisiblePoint(int i) { var q = Card(i); return q.TransformPoint(new Vector3(-0.32f, 0.25f, 0)); }       // 沒被右邊那張蓋住的地方
    }
}
