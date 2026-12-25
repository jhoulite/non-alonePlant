using System; using System.Collections.Generic; using System.Linq; using UnityEngine; using Slice;
// 播放中執行：打一局牌，量帽子和爺爺的腳在畫面上的最小距離（像素，負的是重疊）、爺爺最右邊到哪
var g = SliceGame.Instance; g.Hold = true; g.Auto = null; g.Suite = null; g.Input.Scripted = true; g.Restart(Beat.Cards, 4242); var cam = g.Stage.Cam;
Vector2[] Pts(Transform t) { var r = new List<Vector2>(); foreach (var f in t.GetComponentsInChildren<MeshFilter>()) foreach (var v in f.sharedMesh.vertices) { var p = cam.WorldToViewportPoint(f.transform.TransformPoint(v)); r.Add(new Vector2(p.x * 1920, (1 - p.y) * 1080)); } return r.ToArray(); }
float Cr(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
Vector2[] Hull(Vector2[] p) { var s = p.OrderBy(v => v.x).ThenBy(v => v.y).ToArray(); var h = new List<Vector2>(); foreach (var pass in new[] { s, s.Reverse().ToArray() }) { int b = h.Count; foreach (var v in pass) { while (h.Count >= b + 2 && Cr(h[h.Count - 2], h[h.Count - 1], v) <= 0) h.RemoveAt(h.Count - 1); h.Add(v); } h.RemoveAt(h.Count - 1); } return h.ToArray(); }
float Gap(Vector2[] A, Vector2[] B) { float best = -1e9f; foreach (var (P, Q) in new[] { (A, B), (B, A) }) for (int i = 0; i < P.Length; i++) { var e = P[(i + 1) % P.Length] - P[i]; if (e.sqrMagnitude < 1e-4f) continue; var n = new Vector2(e.y, -e.x).normalized; best = Mathf.Max(best, Q.Min(q => Vector2.Dot(q - P[i], n))); } return best; }      // 分離軸：正的是空隙
Transform T(Actor a, string n) => g.Stage.Cast[a].Root.GetComponentsInChildren<Transform>().First(x => x.name == n);
var min = new Dictionary<string, float>(); var right = new Dictionary<string, float>(); void Low(string k, float v) { if (!min.ContainsKey(k) || v < min[k]) min[k] = v; } void Max(string k, float v) { if (!right.ContainsKey(k) || v > right[k]) right[k] = v; }
void Click(Vector2 p) { g.Input.Script(p, true); g.Advance(0.03f); g.Input.Script(p, false); g.Advance(0.03f); }
for (int k = 0; k < 1500 && !(g.Cards != null && g.Cards.Over && g.CardStep == ""); k++)
{
    g.Advance(0.1f); var t = g.Targets(); if (g.CardStep == "" && t.ContainsKey("deck") && k > 60) Click(t["deck"]); else if (t.ContainsKey("pair")) Click(t["pair"]); else if (t.ContainsKey("card:0")) { if (t.ContainsKey("btn:main")) Click(t["btn:main"]); else Click(t["card:0"]); }
    if (g.Cards == null || g.CardStep == "" || g.Flow.Current != Beat.Cards) { if (g.Flow.Current != Beat.Cards) break; continue; } if (k % 2 != 0) continue;
    var hat = Hull(Pts(T(Actor.Player, "Head"))); string who = g.CardStep == "flip" || g.CardStep == "reaction" || g.CardStep == "collect" ? g.CardStep : g.CurrentDrawer.ToString(); foreach (var l in new[] { "Leg_L", "Leg_R" }) Low(who + "/" + l, Gap(hat, Hull(Pts(T(Actor.Grandpa, l)))));
    foreach (var n in new[] { "Head", "Body" }) Max(n, Pts(T(Actor.Grandpa, n)).Max(p => p.x)); var fan = g.Stage.Fans[Actor.Grandpa]; for (int i = 0; i < fan.Count; i++) Max("cards", cam.WorldToViewportPoint(fan.Card(i).TransformPoint(new Vector3(0.5f, 0, 0))).x * 1920);
}
g.Input.Scripted = false; g.Hold = false; g.Restart(Beat.Arrive, 1); return "gap " + string.Join("  ", min.OrderBy(x => x.Value).Select(x => $"{x.Key} {x.Value:0}")) + "\nright " + string.Join("  ", right.Select(x => $"{x.Key} {x.Value:0}"));
