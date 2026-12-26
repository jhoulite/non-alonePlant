using System.Collections.Generic; using System.Linq; using UnityEngine; using Slice;
// 播放中執行：打很多局，把爺爺抽玩家的每一次分成四種（沒抬／抬了沒拿那張／拿走抬高的鬼／拿走抬高的別張），比對步驟、動作、聲音和秒數（平衡 §3-4）
var g = SliceGame.Instance; g.Hold = true; g.Auto = null; g.Suite = null; g.Input.Scripted = true; g.LessonSeen = true; var mid = new Vector2(0.5f, 0.97f); void Click(Vector2 p) { g.Input.Script(p, true); g.Advance(0.02f); g.Input.Script(p, false); g.Advance(0.02f); g.Input.Script(mid, false); g.Advance(0.02f); } bool Tap(string n) { if (!g.Targets().ContainsKey(n)) return false; Click(g.Targets()[n]); return true; }
var seen = new Dictionary<string, HashSet<string>>(); var many = new Dictionary<string, int>(); var rng = new System.Random(8); int games = 0; bool Until(System.Func<bool> f, float sec) { for (float t = 0; t < sec; t += 0.02f) { if (f()) return true; g.Advance(0.02f); } return f(); }
for (int seed = FROM; seed < TO; seed++)
{
    g.Restart(Beat.Cards, seed); Until(() => g.Targets().ContainsKey("deck"), 12); g.Advance(0.6f); Tap("deck"); int turn = -1;
    for (int k = 0; k < 20000 && g.Flow.Current == Beat.Cards && !(g.Cards != null && g.Cards.Over && g.CardStep != "quiet"); k++)
    {
        g.Advance(0.02f); if (g.CardStep == "pair") Tap("pair"); else if (g.Targets().ContainsKey("card:0")) Tap("card:0"); if (g.Cards == null) continue;
        if (g.CurrentDrawer == Actor.Grandpa && g.TurnTarget == Actor.Player && g.CardStep == "turnShift" && turn != g.Cards.Records.Count) { turn = g.Cards.Records.Count; int mode = rng.Next(3); var h = g.Cards.HandOf(Actor.Player); int ghost = h.ToList().IndexOf(CardGame.Ghost); if (mode == 1 && ghost >= 0) Tap("raise:" + ghost); else if (mode >= 1) Tap("raise:" + rng.Next(h.Count)); }
    }
    games++; var show = g.Logs.cardShow; int d = 0; for (int i = 0; i < show.Count; i++)
    {
        if (show[i].type != "step" || show[i].step != "turnShift" || d >= g.Logs.draws.Count) continue; var r = g.Logs.draws[d++]; if (r.drawer != "grandpa" || r.target != "player") continue;
        string kind = r.raised < 0 ? "not raised" : !r.raisedTaken ? "raised, another taken" : r.raisedCard == 0 ? "raised ghost taken" : "raised other taken"; many[kind] = many.TryGetValue(kind, out int c) ? c + 1 : 1; var steps = new List<string>(); int j = i; string Q(double x) => (System.Math.Round(x / 0.04) * 0.04).ToString("0.00");
        for (; j < show.Count - 1; j++) { if (j > i && show[j].type == "step" && show[j].step == "turnShift") break; if (show[j].type != "step") { steps.Add("[" + show[j].type + "]"); continue; } int n = j + 1; while (n < show.Count && show[n].type != "step") n++; steps.Add($"{show[j].step}/{show[j].action}/{show[j].sound}/{(n < show.Count ? Q(show[n].time - show[j].time) : "-")}"); if (show[j].step == "quiet") break; }
        string line = string.Join(" ", steps); if (!seen.ContainsKey(kind)) seen[kind] = new HashSet<string>(); seen[kind].Add(line);
    }
}
g.Input.Scripted = false; g.Hold = false; g.Restart(Beat.Arrive, 1); return $"{games} games\n" + string.Join("\n", many.Select(x => $"{x.Key}: {x.Value}")) + "\n" + string.Join("\n", seen.Select(x => x.Key + " (" + x.Value.Count + " kinds)\n    " + string.Join("\n    ", x.Value.Take(6))));
