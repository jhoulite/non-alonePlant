using System.Collections.Generic; using System.Linq; using System.Reflection; using UnityEngine; using Slice;
// 播放中執行：牌局結尾（作者 2026-12-25「不要苦笑」「用這個動作」「照這兩點改」）。三個人各輸一次，都是同一套
var g = SliceGame.Instance; g.Hold = true; g.Auto = null; g.Suite = null; g.Input.Scripted = true; g.Stage.Light.ReduceMotion = false; var log = new List<string>(); int bad = 0; void Is(string n, bool ok, string more = "") { if (!ok) bad++; log.Add((ok ? "ok   " : "FAIL ") + n + (more == "" ? "" : "  " + more)); }
const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic; T Get<T>(object o, string n) => (T)o.GetType().GetField(n, F).GetValue(o);
var mid = new Vector2(0.5f, 0.97f); void Click(Vector2 p) { g.Input.Script(p, false); g.Advance(0.03f); g.Input.Script(p, true); g.Advance(0.03f); g.Input.Script(p, false); g.Advance(0.03f); g.Input.Script(mid, false); g.Advance(0.03f); }
bool Tap(string n) { var t = g.Targets(); if (!t.ContainsKey(n)) return false; Click(t[n]); return true; } bool Until(System.Func<bool> f, float sec) { for (float t = 0; t < sec; t += 0.05f) { if (f()) return true; g.Advance(0.05f); } return f(); }
var all = new[] { Actor.Stranger, Actor.Grandpa, Actor.Player }; var cfg = Get<Balance>(g, "balance").card; var from = cfg.drawFrom.First(d => d.drawer == Actor.Player).first; var third = all.First(a => a != from && a != Actor.Player);
// 把牌換成「玩家再抽一張就結束」，指定誰輸
bool ToEnd(Actor loser)
{
    g.Restart(Beat.Cards, 4242); if (!Until(() => g.Targets().ContainsKey("deck"), 12)) return false; g.Advance(0.6f); g.LessonSeen = true; Tap("deck"); if (Until(() => g.CardStep == "pair", 12)) { g.Advance(0.2f); Tap("pair"); } typeof(SliceGame).GetField("pairTaught", F).SetValue(g, true); if (!Until(() => g.CurrentDrawer == Actor.Player && g.CardStep == "think" && g.Targets().ContainsKey("card:0"), 60)) return false;
    var h = new List<int>[3]; for (int i = 0; i < 3; i++) h[i] = new List<int>(); h[(int)Actor.Player].Add(1); h[(int)from].Add(2); h[(int)loser].Add(CardGame.Ghost); if (loser == from) h[(int)from].Reverse();
    var game = CardGame.FromHands(cfg, h, new System.Random(1)); while (game.BeginTurn(out var who, out _) && who != Actor.Player) { } typeof(SliceGame).GetField("cards", F).SetValue(g, game);
    Get<PlayerHandView>(g, "hand").Set(game.HandOf(Actor.Player)); foreach (var a in g.Stage.Fans.Keys) g.Stage.Fans[a].SetCount(game.HandOf(a).Count); g.Advance(0.3f); int pick = h[(int)from].IndexOf(2);
    Tap("card:" + pick); g.Advance(0.2f); Tap("btn:main"); return Until(() => g.CardStep == "flip", 20) && g.Cards.Loser == loser;
}
bool OpenHands(Puppet p) => Mathf.Min(p.HandWorld(0).y, p.HandWorld(1).y) - p.Root.position.y > 0.38f && (p.HandWorld(0) - p.HandWorld(1)).magnitude > 0.65f && Mathf.Max(p.Root.InverseTransformPoint(p.HandWorld(0)).z, p.Root.InverseTransformPoint(p.HandWorld(1)).z) < (p.Actor == Actor.Player ? 0.6f : 0.4f);      // 兩手都離開膝蓋、分開，不往前平伸（平伸是「伸手拿牌」）
// 焦木在畫面上有沒有被玩家的身體擋住：牌面取 25 點，數落在帽子和身體輪廓裡的
float Cr(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
Vector2[] Hull(Vector2[] p) { var s = p.OrderBy(v => v.x).ThenBy(v => v.y).ToArray(); var h = new List<Vector2>(); foreach (var pass in new[] { s, s.Reverse().ToArray() }) { int b = h.Count; foreach (var v in pass) { while (h.Count >= b + 2 && Cr(h[h.Count - 2], h[h.Count - 1], v) <= 0) h.RemoveAt(h.Count - 1); h.Add(v); } h.RemoveAt(h.Count - 1); } return h.ToArray(); }
Vector2 Px(Vector3 w) { var p = g.Stage.Cam.WorldToViewportPoint(w); return new Vector2(p.x * 1920, (1 - p.y) * 1080); }
float Hidden(Transform card)
{
    var cam = g.Stage.Cam; int inside = 0; var hulls = g.Stage.Cast[Actor.Player].Root.GetComponentsInChildren<MeshFilter>().Where(m => m.gameObject.activeInHierarchy).Select(m => Hull(m.sharedMesh.vertices.Select(v => Px(m.transform.TransformPoint(v))).ToArray())).ToArray(); float near = Vector3.Distance(cam.transform.position, g.Stage.Cast[Actor.Player].HeadAt);
    if (Vector3.Distance(cam.transform.position, card.position) < near) return 0; for (int i = 0; i < 25; i++) { var q = Px(card.TransformPoint(new Vector3((i % 5) / 4f - 0.5f, (i / 5) / 4f - 0.5f, 0))); if (hulls.Any(h => { for (int k = 0; k < h.Length; k++) if (Cr(h[k], h[(k + 1) % h.Length], q) < 0) return false; return true; })) inside++; } return inside / 25f;
}
foreach (var loser in all)
{
    if (!ToEnd(loser)) { Is($"{loser} loses: reached the end", false, $"{g.CardStep} {g.Cards?.Loser}"); continue; }
    var moves = all.ToDictionary(a => a, a => new HashSet<string>()); var open = all.ToDictionary(a => a, a => 0f); float hidden = 0, chin = 9; var sec = new Dictionary<string, float> { ["flip"] = 0, ["reaction"] = 0, ["collect"] = 0 }; var me = g.Stage.Cast[loser]; var pile = g.Stage.Pile.position; float still = 0, atPile = 9, nodAt = -1, near = 9; Vector3 last = Vector3.zero, rest = Vector3.zero; bool face = true;
    while (g.Flow.Current == Beat.Cards && sec.Values.Sum() < 14)
    {
        string step = g.CardStep == "" ? "collect" : g.CardStep; g.Advance(0.05f); sec[step] += 0.05f; if (g.CardStep != "reaction") continue;
        if (Get<Move>(me, "move") == Move.Nod && me.Look.HasValue) chin = Mathf.Min(chin, me.Look.Value.y); foreach (var a in all) { var p = g.Stage.Cast[a]; moves[a].Add(Get<Move>(p, "move").ToString()); }
        var card = Get<List<Transform>>(g, "loose").LastOrDefault(); if (card == null) { face = false; continue; } var flat = card.position; flat.y = 0; var seat = me.Root.position; seat.y = 0; var c = pile; c.y = 0;
        if ((card.position - last).magnitude < 0.0005f && (flat - c).magnitude > 0.45f) { still += 0.05f; rest = card.position; near = (flat - seat).magnitude; if (nodAt < 0 && Get<Move>(me, "move") == Move.Nod) nodAt = still; hidden = Mathf.Max(hidden, Hidden(card)); foreach (var a in all) if (OpenHands(g.Stage.Cast[a])) open[a] += 0.05f; } last = card.position; atPile = (flat - c).magnitude;
    }
    string seen = string.Join(" ", moves.Select(m => m.Key + "=" + string.Join("/", m.Value.Where(x => x != "None"))));
    Is($"{loser} loses: nobody laughs or smiles", !moves.Values.SelectMany(m => m).Any(m => m == "Wry" || m == "Laugh" || m == "Smile"), seen);
    Is($"{loser} loses: the loser nods, the others do not", moves[loser].Contains("Nod") && all.Where(a => a != loser).All(a => !moves[a].Contains("Nod")), seen);
    Is($"{loser} loses: the card rests about 2 s in front of the loser", still > 1.8f && still < 2.4f && near < 1.2f && nodAt >= 0, $"still={still:0.00} near={near:0.00} nodAt={nodAt:0.00}");
    Is($"{loser} loses: the other two open their empty hands meanwhile", all.Where(a => a != loser).All(a => open[a] > 1) && open[loser] == 0, string.Join(" ", open.Select(s => $"{s.Key}={s.Value:0.0}s")));
    Is($"{loser} loses: looks up at the others before nodding", chin > 0.4f && chin < 9, $"{chin:0.00}");
    Is($"{loser} loses: nothing covers the card while it rests", hidden == 0, $"hidden={hidden:P0}");
    Is($"{loser} loses: then it joins the middle, before everything is gathered", atPile < 0.45f && face, $"{atPile:0.00}");
    Is($"{loser} loses: 2 + 5 + 3 seconds", Mathf.Abs(sec["flip"] - 2) < 0.12f && Mathf.Abs(sec["reaction"] - 5) < 0.12f && Mathf.Abs(sec["collect"] - 3) < 0.12f, string.Join(" ", sec.Select(s => $"{s.Key}={s.Value:0.00}")));
}
// 結尾途中離開，牌要收乾淨
foreach (float at in new[] { 0.5f, 2f, 3.4f, 4.6f }) { bool ok = ToEnd(Actor.Stranger) && Until(() => g.CardStep == "reaction", 4); g.Advance(at); Tap("btn:leave"); g.Advance(5); int left = Get<List<Transform>>(g, "loose").Count + g.Stage.Pile.childCount + Get<List<Transform>>(g, "gathering").Count; Is($"leaving {at} s into the reaction leaves no cards behind", ok && left == 0 && g.Logs.leaveBeat == 5, $"left={left} beat={g.Logs.leaveBeat}"); }
return $"failed {bad}\n" + string.Join("\n", log);
