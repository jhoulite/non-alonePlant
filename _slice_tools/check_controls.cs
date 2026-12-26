using System.Collections.Generic; using System.Linq; using UnityEngine; using Slice;
// 播放中執行：一格一格推進，檢查操作（離開鍵、Esc、輪到誰、減少動態、小東西提示）
var g = SliceGame.Instance; g.Hold = true; g.Auto = null; g.Suite = null; g.Input.Scripted = true; var log = new List<string>(); int bad = 0; void Is(string n, bool ok, string more = "") { if (!ok) bad++; log.Add((ok ? "ok   " : "FAIL ") + n + (more == "" ? "" : "  " + more)); }
var mid = new Vector2(0.5f, 0.97f); void Click(Vector2 p) { g.Input.Script(p, false); g.Advance(0.03f); g.Input.Script(p, true); g.Advance(0.03f); g.Input.Script(p, false); g.Advance(0.03f); } void Tap(string n) { var t = g.Targets(); if (t.ContainsKey(n)) Click(t[n]); else log.Add("      no target " + n + " in " + string.Join(",", t.Keys)); } void Esc() { g.Input.Script(mid, false, true); g.Advance(0.03f); }
bool Until(string n, float sec) { for (float t = 0; t < sec; t += 0.1f) { if (g.Targets().ContainsKey(n)) return true; g.Advance(0.1f); } return false; }
Is("exactly one audio listener", Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Length == 1); g.Stage.Light.ReduceMotion = false; g.Restart(Beat.Firewood, 3); g.Advance(1); Tap("btn:gesture"); Is("wheel opens", g.Ui.WheelOpen); Click(g.Ui.ButtonPos("leave")); Is("one click leaves while the wheel is open", g.Flow.PlayerLeft);
g.Restart(Beat.Firewood, 3); g.Advance(1); Tap("btn:settings"); Is("settings open", g.Ui.PanelOpen); Click(g.Ui.ButtonPos("leave")); Is("one click leaves while settings are open", g.Flow.PlayerLeft);
g.Restart(Beat.Firewood, 3); g.Advance(1); Tap("btn:gesture"); Esc(); Is("Esc closes the wheel", !g.Ui.WheelOpen); Tap("btn:settings"); Esc(); Is("Esc closes settings", !g.Ui.PanelOpen); Esc(); Is("Esc never leaves", !g.Flow.PlayerLeft && g.Flow.Current == Beat.Firewood);
// 牌局
g.Restart(Beat.Cards, 4242); Until("deck", 12); g.Advance(0.6f); g.LessonSeen = true; Tap("deck"); if (Until("pair", 12)) { g.Advance(0.5f); Tap("pair"); } bool sawBot = false, wrong = false, raisedOne = false; Until("card:0", 40); if (g.Targets().ContainsKey("card:0"))
{
    // 抽牌只按一下（作者 2026-12-26「四項一起開工」①）：滑過抬起、滑開取消、點一下就抽
    void At(Vector2 p, bool down) { g.Input.Script(p, down); g.Advance(0.05f); } bool Mine() => g.CardStep == "think"; var c1 = g.Targets()["card:0"]; int n0 = g.Cards.HandOf(Actor.Player).Count;
    At(c1, false); g.Advance(1); Is("hovering lifts a card and does not draw", g.Selected == 0 && Mine()); At(mid, false); Is("moving away lowers it", g.Selected == -1 && Mine());
    At(c1, true); At(mid, true); At(mid, false); g.Advance(0.3f); Is("pressing, sliding off and letting go cancels", Mine()); At(c1, true); g.Input.Script(c1, true, true); g.Advance(0.05f); At(c1, false); g.Advance(0.3f); Is("Esc while pressing cancels and never leaves", Mine() && !g.Flow.PlayerLeft);
    Is("no main button is needed to draw", !g.Targets().ContainsKey("btn:main")); Tap("card:0"); g.Advance(0.05f); Is("one click draws", !Mine(), g.CardStep);
    for (int turn = 0; turn < 12 && !sawBot && !g.Cards.Over; turn++) { if (g.Targets().ContainsKey("card:0")) Tap("card:0"); for (int k = 0; k < 400 && !g.Targets().ContainsKey("card:0"); k++) { g.Advance(0.05f); if (g.Targets().ContainsKey("pair")) Tap("pair"); if (g.CurrentDrawer == Actor.Grandpa && g.CardStep == "hold") { sawBot = true; wrong |= g.Hand.MyTurn; raisedOne |= g.Hand.Raised >= 0; } if (g.Cards == null || g.Cards.Over) break; } }
}
Is("grandpa draws from the player: only that card lifts", sawBot && !wrong && raisedOne, $"seen={sawBot} wholeHandUp={wrong} one={raisedOne}");
// 減少動態
g.Restart(Beat.Arrive, 5); g.Stage.Light.ReduceMotion = true; g.Advance(3); Tap("seat_near"); g.Advance(0.1f); var c0 = g.Stage.Cam.transform.position; g.Advance(1.5f); Is("reduced motion: the camera cuts", (c0 - g.Stage.Cam.transform.position).magnitude < 0.001f);
g.Restart(Beat.Firewood, 5); g.Advance(9); var y0 = g.Stage.Logs[2].position.y; float up = 0; for (int i = 0; i < 80; i++) { g.Advance(0.05f); up = Mathf.Max(up, Mathf.Abs(g.Stage.Logs[2].position.y - y0)); } Is("reduced motion: hints do not bob", up < 0.001f, "moved " + up.ToString("0.000"));
// 拍 6：看得出可以留下小東西
foreach (var reduce in new[] { false, true }) { g.Restart(Beat.Farewell, 6); g.Stage.Light.ReduceMotion = reduce; Until("keepsake", 15); float ky = g.Stage.Keepsake.position.y, move = 0, ringOn = 0; for (int i = 0; i < 60; i++) { g.Advance(0.05f); move = Mathf.Max(move, g.Stage.Keepsake.position.y - ky); if ((g.RingView.position - g.Stage.Keepsake.position).magnitude < 0.3f) ringOn = 1; } Is(reduce ? "reduced motion: the keepsake is ringed" : "the keepsake rises once by itself", reduce ? ringOn > 0 && move < 0.001f : move > 0.03f, "moved " + move.ToString("0.000")); }
g.Stage.Light.ReduceMotion = false; g.Input.Scripted = false; g.Hold = false; g.Restart(Beat.Arrive, 1); return $"failed {bad}\n" + string.Join("\n", log);
