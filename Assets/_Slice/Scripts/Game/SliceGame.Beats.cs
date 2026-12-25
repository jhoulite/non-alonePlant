using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Slice
{
    public sealed partial class SliceGame
    {
        float B(string key) => (float)F["beats"][key];
        public double NextTap { get; private set; } = -1;      // 自動試玩用：下一個該敲的時間

        // 拍 1：走近，選一個座位，遠近都行
        IEnumerator Arrive()
        {
            Me.SetStanding(true); Idle(Me); Me.Root.position = stage.Place("spawn"); Me.Face(Vector3.zero); Me.Snap(); ui.Fade(0, 1.8f); Stranger.Look = new Vector3(0, 0.3f, 0); var walk = new Routine(Walk(Me, stage.Place("arrive"))); side.Add(walk); Side(GrandpaSpeaks());
            AddSpot("seat_near", stage.NearMat, 10, 0.05f); AddSpot("seat_far", stage.FarMat, 10, 0.05f); bool far = false; yield return WaitPlayer("seat", () => Clicked("seat_near") || (far = Clicked("seat_far")), new Hint { Bobs = new[] { stage.NearMat, stage.FarMat }, Icon = "g_point", IconsAt = new Func<Vector3>[] { () => stage.NearMat.position, () => stage.FarMat.position } });      // 兩個座位一起指，不偏心
            DropSpots(); walk.Cancel(); stage.Rig.Go(far ? "far" : "sit"); sound.Near = far ? 0.55f : 1; Stranger.Look = Me.HeadAt; var seat = far ? stage.Place("farSeat") : stage.Seat(Actor.Player); var look = far ? Vector3.zero : stage.SeatLook(Actor.Player);
            yield return Walk(Me, seat); yield return SitDown(Me, seat, look); Stranger.Look = Me.HeadAt; if (!far) Stranger.Play(Move.Nod); yield return Wait(1.6f); Stranger.Look = new Vector3(0, 0.35f, 0); logs.satFar = far; flow.Sit(far);
        }
        IEnumerator GrandpaSpeaks()
        {
            yield return Wait(2.4f); Grandpa.EyesClosed = false; Grandpa.Look = Me.HeadAt; yield return Wait(0.8f); ui.Line((string)F["beats"]["grandpaLine"]); yield return Wait(1.5f); Moment("拍1_選座位"); yield return Wait(B("grandpaLineSec") - 1.5f); ui.Line(null); yield return Wait(1); Grandpa.Look = new Vector3(0, 0.2f, 0); Grandpa.EyesClosed = true;
        }

        // 拍 2：點柴，再點火
        IEnumerator Firewood()
        {
            var log = stage.Logs[2]; yield return Wait(0.6f); AddSpot("log", log, 8, 0); float limit = B("strangerTakesOverSec"); yield return WaitPlayer("log", () => Clicked("log"), new Hint { Bobs = new[] { log }, PointAt = () => log.position + Vector3.up * 0.1f, Icon = "g_point" }, limit); DropSpots(); if (gaveUp) { yield return StrangerAddsLog(log); yield return FireGrows(); yield break; }
            Me.HandR = new Vector3(0.02f, 0.42f, 0.42f); Me.HandL = new Vector3(-0.22f, 0.42f, 0.42f); yield return Slide(log, Me.Root.TransformPoint(new Vector3(-0.1f, 0.5f, 0.46f)), 0.55f, 0.15f);
            AddSpot("fire", stage.Campfire, 14, 0.35f); yield return WaitPlayer("fire", () => Clicked("fire"), new Hint { Bobs = new[] { log }, Glow = () => stage.Campfire.position, PointAt = () => stage.Campfire.position + Vector3.up * 0.3f, Icon = "g_give" }, limit); DropSpots(); if (gaveUp) { Idle(Me); yield return StrangerAddsLog(log); yield return FireGrows(); yield break; }
            Me.Play(Move.Toss); yield return Wait(0.25f); Me.HandL = Me.HandR = null; yield return ThrowLog(log, 0.55f); Idle(Me); yield return FireGrows();
        }
        // 沒人動，陌生人就自己添；不催、不失望
        IEnumerator StrangerAddsLog(Transform log) { yield return Slide(log, Stranger.Root.TransformPoint(new Vector3(0, 0.5f, 0.5f)), 0.9f, 0.3f); Stranger.Play(Move.Toss); yield return Wait(0.3f); yield return ThrowLog(log, 0.6f); }
        IEnumerator FireGrows()
        {
            yield return Wait(0.8f); Stranger.Look = Me.HeadAt; yield return Wait(0.5f); Stranger.Play(Move.Nod); yield return Wait(0.45f); Moment("拍2_火變旺_陌生人點頭"); yield return Wait(B("afterLogSec")); Stranger.Look = new Vector3(0, 0.35f, 0); flow.Complete();
        }
        IEnumerator ThrowLog(Transform log, float sec) { var r0 = log.rotation; Side(Tween(sec, k => log.rotation = Quaternion.Slerp(r0, Quaternion.Euler(24, 130, 0), k))); yield return Slide(log, new Vector3(0.04f, 0.2f, -0.06f), sec, 0.45f); sound.AddLog(); }

        // 拍 3：擺鍋，比「詢問」，問號變成辣椒
        IEnumerator AskForChili()
        {
            AddSpot("pot", stage.Pot, 9, 0.12f); Func<Vector3> pot = () => stage.Pot.position + Vector3.up * 0.1f; yield return WaitPlayer("pot", () => Clicked("pot"), new Hint { Bobs = new[] { stage.Pot }, PointAt = pot, Icon = "g_point" }, B("strangerTakesOverSec"));
            DropSpots(); if (gaveUp) { Stranger.Look = stage.Pot.position; Stranger.Play(Move.Give); yield return Wait(0.3f); } yield return PlacePot("potCook"); Func<Vector3> below = BelowPot; var grey = new Color(0.72f, 0.72f, 0.74f, 0.75f);
            ui.Icon("dot", below, 11, new Vector2(-6.4f, 0), Plate); ui.Icon("dot", below, 11, new Vector2(6.4f, 0), Plate); ui.Icon("w_tomato", below, 7.4f, new Vector2(-6.4f, 0), new Color(0.93f, 0.42f, 0.30f)); var q = ui.Icon("q_mark", below, 7.4f, new Vector2(6.4f, 0), grey); foreach (var i in new[] { q }) i.Pop = 1;
            yield return Wait(0.5f); AddSpot("question", () => stage.Cam.ViewportToWorldPoint((Vector3)ui.IconPos(q) + Vector3.forward * 5), 6);
            float limit = B(gaveUp ? "strangerContinuesSec" : "strangerOffersChiliSec"); yield return WaitPlayer("question", () => gesture == "ask" || Clicked("question"), new Hint { Mark = q, PointAt = pot, Icon = "g_ask", IconAt = () => Me.HeadTop }, limit);      // 鍋子是陌生人放的，就只留幾秒讓玩家接手，不再等 60 秒
            DropSpots();
            if (!gaveUp) { if (gesture != "ask") { Me.Play(Move.Ask); Bubble(Me, "g_ask"); } Me.Look = Stranger.HeadAt; side.Clear(); yield return Wait(1.1f); }
            Stranger.Look = Me.HeadAt; Stranger.Play(Move.Nod); yield return Wait(1.0f); stage.Chili.gameObject.SetActive(true); stage.Chili.localScale = Vector3.zero; yield return Tween(0.35f, k => stage.Chili.localScale = Vector3.one * k); Stranger.Look = stage.Chili.position; yield return Wait(0.45f);
            Stranger.Play(Move.Give); yield return Wait(0.3f); sound.Play("item_push"); yield return Slide(stage.Chili, stage.Pot.position + new Vector3(-0.42f, 0, -0.12f), 0.8f); q.Img.texture = library.Tex("w_chili"); q.Tint = new Color(0.95f, 0.32f, 0.22f); q.Pop = 1; sound.Play("chili_on"); yield return Wait(0.35f); Moment("拍3_問號變辣椒"); yield return Wait(B("afterChiliSec")); Me.Play(Move.Nod); yield return Wait(0.7f);
            ui.ClearIcons(); yield return IntoPot(); Stranger.Look = Me.Look = stage.Pot.position; yield return Wait(0.6f); flow.Complete();
        }
        Vector3 BelowPot() => stage.Cam.ViewportToWorldPoint(new Vector3(stage.Rig.View(stage.Pot.position).x, 0.23f, 5));      // UIUX：畫面高 77%，左右對齊鍋子，不壓到火
        IEnumerator PlacePot(string where) { var to = where == "aside" ? stage.Layout["scene"]["pot"].V3() : stage.Place(where); yield return Slide(stage.Pot, to, 0.9f, 0.28f); sound.Play("pot_place"); }
        IEnumerator IntoPot()
        {
            foreach (var t in new[] { stage.Tomato, stage.Chili }) { if (!t.gameObject.activeSelf) continue; yield return Slide(t, stage.Pot.position + Vector3.up * 0.14f, 0.5f, 0.35f); t.gameObject.SetActive(false); stage.Soup.gameObject.SetActive(true); stage.Steam.Puff(3); sound.Play("pot_bubble_match"); yield return Wait(0.15f); }
        }

        // 拍 4：陌生人敲一句、玩家回一句；怎麼按都會煮好，合拍只會更香
        IEnumerator CookTogether()
        {
            if ((stage.Pot.position - stage.Place("potCook")).magnitude > 0.1f) yield return PlacePot("potCook"); if (stage.Tomato.gameObject.activeSelf || stage.Chili.gameObject.activeSelf) { stage.Chili.gameObject.SetActive(true); stage.Chili.localScale = Vector3.one; Stranger.Look = stage.Pot.position; Stranger.Play(Move.Give); yield return IntoPot(); } stage.Soup.gameObject.SetActive(true);
            sound.Bubble(true); Stranger.Look = Me.Look = stage.Pot.position + Vector3.up * 0.2f; Stranger.Lean = 16; Stranger.HandR = new Vector3(0.16f, 0.34f, 0.5f); Me.HandR = new Vector3(0.05f, 0.36f, 0.46f); Me.Lean = 9;
            var cfg = balance.rhythm; var s = new RhythmSession(cfg); double beat = s.BeatSec, phrase = beat * cfg.beatsPerPhrase, lead = cfg.leadInBeats * beat; Func<Vector3> below = BelowPot; int n = cfg.beatsPerPhrase;
            var back = Enumerable.Range(0, n).Select(i => ui.Icon("dot", below, 6.4f, new Vector2((i - (n - 1) / 2f) * 7.6f, 0), Plate)).ToArray(); var mark = Enumerable.Range(0, n).Select(i => ui.Icon("tap_ring", below, 5.2f, new Vector2((i - (n - 1) / 2f) * 7.6f, 0))).ToArray();
            AddSpot("tap_pot", stage.Pot, 16, 0.12f); var hers = new Color(1, 0.70f, 0.38f); var mine = new Color(0.98f, 0.95f, 0.88f); double start = SliceClock.Music + 0.2 + lead; focusLost = false; bool shot = false, counting = true; const float windUp = 0.16f;
            for (int r = 0; r < s.RoundCount; r++)
            {
                s.BeginRound(); var hit = new bool[n]; var row = new SliceLogs.RhythmRow { beats = s.Beats }; int tapped = 0, rung = 0; if (SliceClock.RealTime) foreach (int b in s.Beats) sound.PlayAt("pot_tap_stranger", start + b * beat);
                while (true)
                {
                    double now = SliceClock.Music, t = now - start, mineAt = start + phrase; if (t >= 2 * phrase - cfg.hitWindowSec - 0.02 && r < s.RoundCount - 1 || t >= 2 * phrase) break;
                    if (focusLost) { sound.StopSfx(); while (!Application.isFocused) yield return null; focusLost = false; sound.Bubble(true); s.RestartRound(); Array.Clear(hit, 0, n); row.offsetsMs.Clear(); tapped = rung = 0; counting = true; start = SliceClock.Music + 0.2 + lead; foreach (int b in s.Beats) sound.PlayAt("pot_tap_stranger", start + b * beat); continue; }
                    bool lookingIn = t < 0 && counting, hisTurn = t < phrase; Doing = lookingIn ? "lead" : hisTurn ? "stranger" : "response"; double local = lookingIn ? t + lead : hisTurn ? t : t - phrase; int at = (int)Math.Floor(local / beat); float since = (float)(local - at * beat);
                    if (hisTurn && tapped < s.Beats.Length && t >= s.Beats[tapped] * beat - windUp) { Stranger.Play(Move.Tap); tapped++; } if (!SliceClock.RealTime && rung < s.Beats.Length && t >= s.Beats[rung] * beat) { sound.Play("pot_tap_stranger"); rung++; }
                    if (Clicked("tap_pot") || (Input.Action && !OverUi) || (Input.Pressed && clicked == null && !OverUi))
                    {
                        double p = now - mineAt; var press = p >= -cfg.hitWindowSec - 1e-6 ? s.Press(p) : default; Me.Play(Move.Tap); if (p >= -cfg.hitWindowSec) row.offsetsMs.Add((int)Math.Round(press.OffsetSec * 1000));
                        if (press.Hit) { hit[press.Beat] = true; mark[press.Beat].Pop = 1; sound.Play("pot_tap_player"); sound.Play("pot_bubble_match"); stage.Steam.Puff(4); } else { sound.Play("pot_tap_off"); stage.Steam.Puff(1); }
                        var lb = logs.beats[logs.beats.Count - 1]; if (lb.firstValidInput < 0) lb.firstValidInput = SliceClock.Now;
                    }
                    NextTap = s.Beats.Where(b => !hit[b] && mineAt + b * beat > now - cfg.hitWindowSec).Select(b => mineAt + b * beat).DefaultIfEmpty(-1).First();
                    for (int i = 0; i < n; i++)
                    {
                        bool target = s.Beats.Contains(i), done = lookingIn ? at >= i : hisTurn ? target && at >= i : hit[i]; var m = mark[i]; m.Img.texture = library.Tex(done ? "dot" : "tap_ring"); var c = lookingIn || hisTurn ? hers : mine; bool on = lookingIn || target; c.a = on ? (done ? 1 : 0.85f) : 0.12f; m.Tint = c;      // 自己那句是空心圈，敲到才填滿；靠形狀分辨
                        float pulse = at == i && since < 0.18f ? 1 - since / 0.18f : 0; m.SizeH = 5.2f; m.Rt.sizeDelta = Vector2.one * Ui.U * (5.2f + 1.6f * pulse); back[i].Rt.sizeDelta = Vector2.one * Ui.U * (6.6f + 1.8f * pulse);
                    }
                    stage.Steam.Rate = Mathf.Lerp(2, 9, Mathf.InverseLerp(0.4f, 1, (float)s.Aroma)); if (!shot && r == 2 && !hisTurn && s.Hits >= 1) { shot = true; Moment("拍4_換你敲鍋"); } yield return null;
                }
                row.hits = s.Hits; counting = false; logs.rhythm.Add(row); s.EndRound(); start += 2 * phrase;
            }
            NextTap = -1; logs.aroma = Math.Round(s.Aroma, 4); Doing = "serve"; ui.ClearIcons(); DropSpots(); sound.Bubble(false); Stranger.Play(Move.Smile); stage.Steam.Puff(8); yield return Wait(0.9f); yield return ServeAndEat(); flow.Complete();
        }
        // 盛兩份，把一份遞出去
        IEnumerator ServeAndEat()
        {
            Idle(Me); Idle(Stranger); Stranger.Look = stage.Pot.position; var mine = stage.BowlPlayer; var his = stage.BowlStranger; var pot = stage.Pot.position + Vector3.up * 0.2f; mine.position = his.position = pot; mine.gameObject.SetActive(true); sound.Play("serve_bowl"); yield return Slide(mine, stage.Place("bowlPlayer"), 0.6f, 0.2f); his.gameObject.SetActive(true); sound.Play("serve_bowl"); yield return Slide(his, stage.Pot.position + new Vector3(0.1f, 0, -0.42f), 0.6f, 0.2f);
            AddSpot("bowl", his, 8, 0.05f); yield return WaitPlayer("bowl", () => Clicked("bowl") || gesture == "give", new Hint { Bobs = new[] { his }, PointAt = () => his.position, Icon = "g_give" }, B("strangerServesHimselfSec")); DropSpots();
            if (!gaveUp) { Me.Play(Move.Give); Me.Look = Stranger.HeadAt; yield return Wait(0.35f); } sound.Play("item_push"); yield return Slide(his, stage.Place("bowlStranger"), 0.8f); Stranger.Look = Me.HeadAt; Stranger.Play(Move.Bow); yield return Wait(1.7f);
            float eat = B("eatSec"); Me.Play(Move.Eat); Stranger.Play(Move.Eat); yield return Wait(0.5f); bool shot = false; double end = SliceClock.Now + eat - 1.4f;
            while (SliceClock.Now < end) { foreach (var x in new[] { (Me, mine), (Stranger, his) }) { var c = x.Item1 == Me ? Me.HandWorld(0) + Vector3.up * 0.02f : (x.Item1.HandWorld(0) + x.Item1.HandWorld(1)) / 2 - Vector3.up * 0.03f; x.Item2.position = Vector3.Lerp(x.Item2.position, c, Ease.Follow(9, dt)); } if (!shot && end - SliceClock.Now < eat * 0.5f) { shot = true; Moment("拍4_一起吃"); } yield return null; }
            Side(Slide(mine, stage.Place("bowlPlayer"), 0.5f)); yield return Slide(his, stage.Place("bowlStranger"), 0.5f); Me.Play(Move.Smile); Stranger.Look = Me.HeadAt; Stranger.Play(Move.Smile); yield return Wait(1.8f); Idle(Stranger); Idle(Me);
        }

        // 坐遠：陌生人過自己的，最多低調邀請兩次。想靠近隨時點近的座位
        IEnumerator FarBeat(Beat b)
        {
            AddSpot("seat_near", stage.NearMat, 10, 0.05f); var f = F["far"]; Side(JoinWatch());
            if (b == Beat.Firewood) { yield return Wait((float)f["logAtSec"]); yield return StrangerAddsLog(stage.Logs[2]); yield return Wait(3); Moment("坐遠_看火"); yield return Wait((float)f["invite1AtSec"] - (float)f["logAtSec"] - 5); }
            else if (b == Beat.Ask) { stage.Pot.position = stage.Place("potCook"); stage.Tomato.gameObject.SetActive(false); stage.Soup.gameObject.SetActive(true); stage.Steam.Rate = 4; Stranger.Look = Me.HeadAt; Stranger.Play(Move.Give); Bubble(Stranger, "w_pot", 6); ui.Show("main", true, "g_nod"); yield return Wait(1.2f); Moment("坐遠_第一次邀請"); yield return Wait((float)f["inviteWaitSec"]); ui.Show("main", false); }
            else if (b == Beat.Cook) { Stranger.Look = stage.Pot.position; stage.Steam.Rate = 5; stage.BowlStranger.gameObject.SetActive(true); stage.BowlStranger.position = stage.Place("bowlStranger"); sound.Play("serve_bowl"); float meal = (float)f["mealSec"]; yield return Wait(2); Stranger.Play(Move.Eat); yield return Wait(meal - 2); }
            else
            {
                stage.Steam.Rate = 2; stage.BowlStranger.gameObject.SetActive(false); yield return PlacePot("aside"); stage.Deck.gameObject.SetActive(true); sound.Play("card_gather"); Stranger.Look = Me.HeadAt; Stranger.Play(Move.Ask); Bubble(Stranger, "card_back", 6); ui.Show("main", true, "g_nod"); yield return Wait(1.2f); Moment("坐遠_第二次邀請"); yield return Wait((float)f["inviteWaitSec"]); ui.Show("main", false);
                Grandpa.EyesClosed = false; stage.Fans[Actor.Stranger].SetCount(5); stage.Fans[Actor.Grandpa].SetCount(5); HoldCards(Stranger); HoldCards(Grandpa); Stranger.Look = Grandpa.HeadAt; Grandpa.Look = Stranger.HeadAt; yield return Wait((float)f["cardsSec"]); PackCards(); yield return Wait(2);
            }
            CloseBeat(true); flow.Skip();
        }
        IEnumerator JoinWatch()
        {
            while (!Clicked("seat_near") && !Main && gesture != "nod") yield return null; var at = flow.Current; Interrupt(); PackCards(); foreach (var p in stage.Cast.Values) if (p != Me) Idle(p); flow.Join(); ui.Show("main", false); main = new Routine(ComeCloser());
        }
        IEnumerator ComeCloser()
        {
            stage.Rig.Go("sit"); sound.Near = 1; Me.Play(Move.Nod); yield return Wait(0.6f); yield return StandUp(Me); yield return Walk(Me, new Vector3(-0.6f, 0, -2.7f), stage.Seat(Actor.Player)); yield return SitDown(Me, stage.Seat(Actor.Player), stage.SeatLook(Actor.Player)); Stranger.Look = Me.HeadAt; Stranger.Play(Move.Smile); yield return Wait(1.5f); CloseBeat(false); yield return Play();
        }

        // 沒燒完的柴挪到火堆後面，把中間空出來（打牌和留小東西用）
        void TidyLogs() { var to = stage.Place("logsAside"); int k = 0; foreach (var l in stage.Logs) if (l.gameObject.activeSelf) { var at = to + new Vector3((k++ - 0.5f) * 0.14f, 0, 0); if ((l.position - at).magnitude > 0.1f) Side(Slide(l, at, 0.9f, 0.1f)); } }

        // 拍 6：離別。鞠躬、留下小東西，或直接走；不出文字
        IEnumerator Farewell()
        {
            stage.Light.SetBoost(F["light"].F("farewellBoost"), 3); TidyLogs(); hand.Visible = false; bool chosen = false, left = false; stage.Keepsake.position = flow.Far ? Me.Root.TransformPoint(new Vector3(0.45f, 0, 0.2f)) : stage.Place("keepsakeStart"); var place = stage.Place("keepsakePlace"); stage.Steam.Rate = Mathf.Min(stage.Steam.Rate, 2);
            IEnumerator Choose(float window)      // 不選也沒關係，時間到就繼續
            {
                stage.Keepsake.gameObject.SetActive(true); AddSpot("keepsake", stage.Keepsake, 7, 0.03f); Side(RiseOnce(stage.Keepsake, () => left)); ui.Show("main", true, "g_bow"); double end = SliceClock.Now + window;
                while (SliceClock.Now < end)
                {
                    if (Main || gesture == "bow") { if (Main) { Me.Play(Move.Bow); sound.Play("ui_tap"); } logs.farewellChoice = left ? "keepsake+bow" : "bow"; chosen = true; ui.Show("main", false); yield return Wait(1.3f); if (Stranger.Root.gameObject.activeSelf) Stranger.Play(Move.Nod); end = Math.Min(end, SliceClock.Now + 3); }
                    if (Clicked("keepsake")) { DropSpots("keepsake"); StopBob(); left = true; logs.farewellChoice = chosen ? "bow+keepsake" : "keepsake"; Me.Play(Move.Give); yield return Slide(stage.Keepsake, place, 0.9f, 0.18f); sound.Play("keepsake_down"); Stranger.Look = place; yield return Wait(0.6f); Stranger.Look = Me.HeadAt; Stranger.Play(Move.Nod); end = Math.Min(Math.Max(end, SliceClock.Now + 2), SliceClock.Now + 4); }
                    yield return null;
                }
                DropSpots(); ui.Show("main", false); if (!left) stage.Keepsake.gameObject.SetActive(false);
            }
            IEnumerator HisKeepsake() { if (left || !Stranger.Root.gameObject.activeSelf) yield break; stage.Keepsake.position = Stranger.Root.TransformPoint(new Vector3(0.1f, 0.5f, 0.45f)); stage.Keepsake.gameObject.SetActive(true); Stranger.Play(Move.Give); yield return Slide(stage.Keepsake, place, 1.0f, 0.1f); sound.Play("keepsake_down"); left = true; }

            if (flow.PlayerLeft)
            {
                Side(StandUp(Me)); bool here = Stranger.Root.gameObject.activeSelf && Stranger.WalkSpeed <= 0; if (here) Stranger.Look = Me.HeadAt; Grandpa.EyesClosed = false; Grandpa.Look = Me.HeadAt; yield return Wait(0.7f); Me.Look = Stranger.HeadAt; if (here) Stranger.Play(Move.Nod); yield return Choose(B("leaveChoiceSec")); yield return Wait(0.3f); Me.Look = null; Side(Follow(Me));
                var path = (flow.Far ? F["places"]["farExit"] : F["places"]["playerExit"]).Select(p => p.V3()).ToArray(); var walk = new Routine(Walk(Me, path)); side.Add(walk); yield return Wait(1.4f); if (here) Stranger.Play(Move.Wave); yield return Wait(1.6f); Moment("拍6_玩家離開"); if (here) yield return HisKeepsake(); while (!walk.Done) yield return null; Gone(Me); if (here) Stranger.Look = new Vector3(0, 0.35f, 0);
            }
            else
            {
                yield return Wait(0.8f); yield return StandUp(Stranger); Stranger.Look = Me.HeadAt; var r0 = Stranger.Root.rotation; var to = Me.Root.position - Stranger.Root.position; to.y = 0; yield return Tween(0.6f, k => Stranger.Root.rotation = Quaternion.Slerp(r0, Quaternion.LookRotation(to), k)); Me.Look = Stranger.HeadAt; Stranger.Play(Move.Bow); yield return Wait(1.0f); Moment("拍6_陌生人道別"); yield return Wait(1.2f);
                yield return Choose(B("farewellWaitSec")); yield return HisKeepsake(); yield return Wait(0.8f); Stranger.Look = null; var walk = new Routine(Walk(Stranger, F["places"]["strangerExit"].Select(p => p.V3()).ToArray())); side.Add(walk); Side(WatchGo()); yield return Wait(2.6f); Moment("拍6_背影走遠"); while (!walk.Done) yield return null; Gone(Stranger); Me.Look = stage.Keepsake.position;
            }
            Grandpa.Look = new Vector3(0, 0.2f, 0); Grandpa.EyesClosed = true; float linger = B("lingerSec"); stage.Light.SetBoost(1, linger + B("fadeSec")); yield return Wait(linger * 0.6f); Moment("拍6_餘溫"); yield return Wait(linger * 0.4f); ui.Show("leave", false); ui.Show("settings", false); ui.Show("gesture", false); ui.Fade(1, B("fadeSec")); yield return Wait(B("fadeSec") + 0.4f); flow.Complete();
        }
        IEnumerator WatchGo() { while (Stranger.Root.gameObject.activeSelf) { Me.Look = Stranger.HeadAt; yield return null; } }
        IEnumerator Follow(Puppet p) { while (p.Root.gameObject.activeSelf) { foreach (var o in stage.Cast.Values) if (o != p && o.WalkSpeed <= 0) o.Look = p.HeadAt; yield return null; } }
        void Gone(Puppet p) { p.Root.gameObject.SetActive(false); p.Shadow.gameObject.SetActive(false); }
    }
}
