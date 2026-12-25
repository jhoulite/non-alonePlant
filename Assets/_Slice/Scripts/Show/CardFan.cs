using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Slice
{
    // 對手手上的牌：只有牌背和張數，沒有任何牌的身分。大小用畫面高的 % 換算（greybox_layout.scene.fans）。
    public sealed class CardFan
    {
        readonly JToken openCfg, closedCfg; readonly Transform root; readonly List<Transform> quads = new List<Transform>(); readonly List<float> lift = new List<float>(); readonly Material mat;
        public int Raised = -1; public float Open; public bool Bob; float open; float shown;
        float w, h, m = 1, rb, upH, a = 1;

        public CardFan(string name, JToken fans, Material back) { openCfg = fans["open"]; closedCfg = fans["closed"]; mat = back; root = new GameObject("Fan_" + name).transform; }
        public int Count => quads.Count;
        public void SetCount(int n)
        {
            while (quads.Count > n) RemoveAt(quads.Count - 1);
            while (quads.Count < n)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "Back"; Stage.Kill(q.GetComponent<Collider>()); q.transform.SetParent(root, false); var r = q.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; quads.Add(q.transform); lift.Add(0);
            }
        }
        public void RemoveAt(int i) { Stage.Kill(quads[i].gameObject); quads.RemoveAt(i); lift.RemoveAt(i); Raised = -1; }
        public void Show(bool on) => root.gameObject.SetActive(on);

        public void Tick(Camera cam, Vector3 hand, float dt)
        {
            open = Mathf.Lerp(open, Open, Ease.Follow(5, dt)); shown = Mathf.Lerp(shown, quads.Count, Ease.Follow(6, dt)); float L(string k) => Mathf.Lerp((float)closedCfg[k], (float)openCfg[k], open);
            var rot = cam.transform.rotation; var pos = hand + (cam.transform.position - hand).normalized * L("towardCameraM"); m = 2f * Vector3.Dot(pos - cam.transform.position, rot * Vector3.forward) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 100f;
            a = L("perCardDeg"); w = L("cardWidthH"); h = L("cardHeightH"); rb = L("exposeBottomH") / (2f * Mathf.Sin(a * 0.5f * Mathf.Deg2Rad)); upH = L("handUpH"); root.SetPositionAndRotation(pos, rot);
            for (int i = 0; i < quads.Count; i++)
            {
                float bob = !Bob ? 0 : Motion.Reduce ? 0.8f : 0.8f * (1 + Mathf.Sin((float)SliceClock.Now * 3.2f)); lift[i] = Mathf.Lerp(lift[i], (i == Raised ? (float)openCfg["liftH"] : 0) + bob, Ease.Follow(14, dt));      // 提示時全部一起起伏
                float t = (i - (quads.Count - 1) * 0.5f) * a, r = rb + h * 0.5f + lift[i]; var q = quads[i];
                q.localScale = new Vector3(w * m, h * m, 1); q.localRotation = Quaternion.Euler(0, 0, -t); q.localPosition = new Vector3(Mathf.Sin(t * Mathf.Deg2Rad) * r * m, (Mathf.Cos(t * Mathf.Deg2Rad) * r - rb - upH) * m, -0.006f * i);
            }
        }
        bool Inside(int i, float lifted, Vector2 at)
        {
            float t = (i - (quads.Count - 1) * 0.5f) * a, r = rb + h * 0.5f + lifted; var l = Quaternion.Euler(0, 0, t) * (Vector3)(at - new Vector2(Mathf.Sin(t * Mathf.Deg2Rad) * r, Mathf.Cos(t * Mathf.Deg2Rad) * r - rb - upH)); return Mathf.Abs(l.x) <= w * 0.5f && Mathf.Abs(l.y) <= h * 0.5f;
        }
        // 畫面座標（0–1，左下起算）點到第幾張；右邊的牌壓在左邊上面。
        // 一律用沒抬起時的位置判定，所以牌抬起後停在原處再點，還是同一張，也不會上下跳。
        public int HitTest(Camera cam, Vector2 viewport)
        {
            var ray = cam.ViewportPointToRay(viewport); var plane = new Plane(root.forward, root.position); if (!plane.Raycast(ray, out float d)) return -1; var p = ray.GetPoint(d);
            var at = (Vector2)root.InverseTransformPoint(p) / m; int rest = -1; for (int i = quads.Count - 1; i >= 0 && rest < 0; i--) if (Inside(i, 0, at)) rest = i;
            if (Raised >= 0 && Raised < quads.Count && rest < Raised && Inside(Raised, lift[Raised], at)) return Raised;      // 抬起後露出來的部分也算
            return rest;
        }
        public Transform Card(int i) => quads[Mathf.Clamp(i, 0, quads.Count - 1)];
        public Vector3 Center => root.position;
        public Vector3 VisiblePoint(int i) { var q = Card(i); return q.TransformPoint(new Vector3(-0.32f, 0.25f, 0)); }       // 沒被右邊那張蓋住的地方
    }
}
