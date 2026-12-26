using System; using System.Collections.Generic; using System.Linq; using Slice; using UnityEngine;
// 第五版敲鍋（UIUX §10-2、平衡 §2）。在播放模式裡跑：unity command script eval --file _slice_tools/check_cook.cs
var g = SliceGame.Instance; var o = new List<string>(); int bad = 0; void Ok(bool yes, string what) { if (!yes) bad++; o.Add((yes ? "ok   " : "FAIL ") + what); }
g.Hold = true; g.Auto = null; g.Suite = null; g.Input.Scripted = true; g.Stage.Light.ReduceMotion = false; var mid = new Vector2(0.5f, 0.97f); g.Input.Script(mid, false);
bool Until(Func<bool> f, float sec) { for (float t = 0; t < sec; t += 0.02f) { if (f()) return true; g.Advance(0.02f); } return f(); }
void Pot() { g.Input.Script(g.Targets()["tap_pot"], true); g.Advance(0.017f); g.Input.Script(g.Targets()["tap_pot"], false); g.Advance(0.017f); g.Input.Script(mid, false); }
int Sounds(string n) => g.Sound.Played.Count(p => p.name == n); List<double> At(string n) => g.Sound.Played.Where(p => p.name == n).Select(p => p.time).ToList(); void Start(int seed) { g.Sound.Played.Clear(); g.Restart(Beat.Cook, seed); Until(() => g.Doing == "demo", 10); }

// 示範：先敲不算，換你之後什麼時候敲都算
Start(5); Ok(g.HisLane.Shown && !g.MyLane.Shown && !g.PotLit, "示範時只看得到陌生人的圈，鍋子不亮"); g.Advance(0.8f); Ok(g.HisLane.Filled(0) && !g.HisLane.Filled(2), "陌生人敲到第 1 拍，圈填滿"); Pot(); Ok(Sounds("pot_tap_off") == 1 && Sounds("pot_tap_player") == 0, "陌生人還在敲時先敲：有聲音，但不算對錯");
Ok(Until(() => g.Doing == "try", 5) && g.PotLit && g.MyLane.Shown && !g.HisLane.Shown, "換你：鍋子亮、玩家的圈出現、陌生人的圈收起"); Ok(Sounds("turn_cue") == 1 && Sounds("beat_pulse") == 0, "換你的提示聲一次，示範沒有底拍");
g.Advance(3.3f); Pot(); g.Advance(0.05f); Ok(g.MyLane.Filled(0) && !g.MyLane.Filled(2) && Sounds("pot_tap_player") == 1, "隔很久才敲，第一下也算對"); Ok(g.Doing == "try", "還在等第二下"); g.Advance(5); Pot(); g.Advance(0.05f); Ok(g.MyLane.Filled(2), "第二下填滿第二個圈");
Ok(Until(() => g.Doing == "lead", 3), "兩下敲完進預備拍"); g.Advance(0.5f); Ok(!g.MyLane.Shown && !g.HisLane.Shown, "預備拍沒有圓圈"); Ok(Until(() => g.Doing == "stranger", 5) && Sounds("beat_lead") == 4, "預備四聲"); var row = g.Logs.rhythm[0]; Ok(row.demo && row.demoTaps == 2 && row.hits == 0 && !row.byStranger && row.offsetsMs.Count == 0, "紀錄：示範輪另外標，不記時間差");

// 計時：每一輪都按得準
bool early = true, oneRing = true, dark = true, closesOnTime = true, missFades = true; int rounds = 0; var sizes = new List<string>();
while (g.Flow.Current == Beat.Cook && g.Doing != "serve" && rounds < 9)
{
    if (!Until(() => g.Doing == "stranger", 7)) break; rounds++; while (g.Doing == "stranger" && !g.MyLane.Shown) { dark &= !g.PotLit; g.Advance(0.02f); } double shownAt = SliceClock.Now; early &= g.PotLit; if (rounds == 1) { early &= g.HisLane.Shown == false; g.Advance(0.3f); Ok(g.MyLane.Closing == 0 && g.MyLane.OuterScale(0) > 1.4f && g.MyLane.OuterScale(0) < 1.8f, "圈往內縮，過 0.3 秒約縮一半：" + g.MyLane.OuterScale(0).ToString("0.00")); }
    int taps = 0; float last = 9; while (g.Doing == "stranger" || g.Doing == "response") { if (g.MyLane.Closing >= 0) last = Math.Min(last, g.MyLane.OuterScale(g.MyLane.Closing)); if (g.NextTap > 0 && SliceClock.Music >= g.NextTap - 0.01) { sizes.Add(last.ToString("0.00")); closesOnTime &= last < 1.06f; last = 9; if (taps == 0) early &= Math.Abs(SliceClock.Now - shownAt - 0.75) < 0.05; Pot(); taps++; } else g.Advance(0.01f); if (g.Doing == "stranger" && !g.MyLane.Shown) break; }
}
Ok(rounds == 4, "計時 4 輪：" + rounds); Ok(early, "玩家的圈都比第一下早 0.75 秒出現"); Ok(dark, "陌生人敲的時候鍋子不亮"); Ok(closesOnTime, "外圈貼上的那一刻就是該敲的時候");
Until(() => g.Doing == "serve", 3); Ok(g.Logs.rhythm.Count == 5 && g.Logs.rhythm.Skip(1).All(r => r.hits == r.beats.Length) && Math.Abs(g.Logs.aroma - 1) < 1e-6, "全準：香氣 " + g.Logs.aroma + "，合拍 " + string.Join("/", g.Logs.rhythm.Select(r => r.hits)) + "；圈的大小 " + string.Join(" ", sizes));
Ok(Sounds("beat_pulse") == 32 && Sounds("turn_cue") == 5, $"底拍 {Sounds("beat_pulse")} 下、換你 {Sounds("turn_cue")} 次"); var pulses = At("beat_pulse"); Ok(pulses.Zip(pulses.Skip(1), (a, b) => b - a).All(d => Math.Abs(d - 0.75) < 0.03), "底拍間隔都是 0.75 秒"); Ok(!g.PotLit && !g.MyLane.Shown, "煮好後亮圈和圓圈都收起");

// 完全不按：20 秒再敲一下、30 秒出現手指、60 秒陌生人代敲；照樣煮好
Start(6); double began = SliceClock.Now; Until(() => g.Doing == "try", 5); double asked = SliceClock.Now; int before = Sounds("pot_tap_stranger"); g.Advance(19); int one = Sounds("pot_tap_stranger") - before; g.Advance(2.2f); int two = Sounds("pot_tap_stranger") - before; Ok(one == 0 && two == 1, $"沒敲：20 秒再敲一下（{one}、{two}）"); g.Advance(10); var br = g.Logs.beats.Last(); Ok(br.hintGentle == 1 && br.hintPoint == 1 && br.hintIcon == 1, "10 秒持續亮、30 秒出現手指"); Ok(Until(() => g.Doing == "lead", 35), "60 秒後自己往下"); double waited = SliceClock.Now - asked; Ok(waited > 59.5 && waited < 64, "示範等了 " + waited.ToString("0.0") + " 秒"); Ok(g.Logs.rhythm[0].byStranger, "紀錄：示範由陌生人代敲");
bool missed = false; Until(() => { if (g.Doing == "response" && !g.MyLane.Filled(0)) missed = true; return g.Doing == "serve"; }, 40); double total = SliceClock.Now - began; Ok(missed && g.Doing == "serve" && Math.Abs(g.Logs.aroma - 0.4) < 1e-6, "都沒按：照樣煮好，香氣 " + g.Logs.aroma); Ok(total < 96, "完全不按約 90 秒：" + total.ToString("0")); Ok(g.Logs.rhythm.Skip(3).All(r => r.beats.SequenceEqual(new[] { 0, 2 })), "連續兩個計時輪沒合拍才變簡單：" + string.Join(" ", g.Logs.rhythm.Select(r => string.Join("", r.beats)))); Ok(Until(() => g.Targets().ContainsKey("bowl"), 5), "有盛給你一碗");

// 減少動態：不縮，改成邊變粗；鍋子一直亮不閃
g.Stage.Light.ReduceMotion = true; Start(7); Until(() => g.Doing == "try", 5); Pot(); g.Advance(0.6f); Pot(); Until(() => g.Doing == "lead", 4); g.Advance(0.3f); Ok(g.PotLit, "減少動態：預備拍鍋子一直亮著"); Until(() => g.MyLane.Shown, 9); g.Advance(0.3f); Ok(g.MyLane.Closing == 0 && g.MyLane.OuterScale(0) == 0, "減少動態：外圈不縮"); g.Stage.Light.ReduceMotion = false;
// 中途離開：排好的聲音都取消
Start(8); g.Advance(0.3f); g.Input.Script(g.Ui.ButtonPos("leave"), true); g.Advance(0.02f); g.Input.Script(mid, false); int n = g.Sound.Played.Count(p => p.name.StartsWith("pot_tap") || p.name.StartsWith("beat") || p.name == "turn_cue"); g.Advance(5); Ok(g.Sound.Played.Count(p => p.name.StartsWith("pot_tap") || p.name.StartsWith("beat") || p.name == "turn_cue") == n && !g.PotLit, "離開後不再敲、亮圈收起");
return $"failed {bad}\n" + string.Join("\n", o);
