using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Slice
{
    // 拍 4：陌生人敲一句、玩家回一句；怎麼按都會煮好，合拍只會更香。
    // 第五版（作者 2026-12-26「四項一起開工」）：第 1 輪示範、不計時；之後玩家的圈提早一拍出現。鍋子亮著就是輪到你。
    public sealed partial class SliceGame
    {
        const float WindUp = 0.16f, CueAhead = 0.2f;      // 敲之前手先動；聲音提早多久交給音訊時鐘
        readonly CueQueue cues = new CueQueue(); RhythmLane hisLane, myLane; Transform potGlow; float potGlowA, potGlowTo, potGlowKick; bool potGlowPulse; double demoTapAt;
        public RhythmLane HisLane => hisLane; public RhythmLane MyLane => myLane; public bool PotLit => potGlowTo > 0;

        bool TappedPot() => Clicked("tap_pot") || (Input.Action && !OverUi) || (Input.Pressed && clicked == null && !OverUi);
        void PlayCues() { foreach (var c in cues.Due(SliceClock.Music, SliceClock.RealTime ? CueAhead : 0)) if (SliceClock.RealTime) sound.PlayAt(c.sound, c.at); else sound.Play(c.sound); }
        void PotGlow(bool on, bool pulse = false) { potGlowTo = on ? 1 : 0; potGlowPulse = pulse; }
        // 鍋子周圍的亮圈。減少動態時不閃，只亮著
        void TickPotGlow()
        {
            if (potGlow == null) { potGlow = Stage.Quad("PotGlow", library.Mat("Soft")); potGlow.rotation = Quaternion.Euler(90, 0, 0); }
            potGlowA = Mathf.MoveTowards(potGlowA, potGlowTo, dt * 5); potGlowKick = Mathf.MoveTowards(potGlowKick, 0, dt * 2.2f); bool on = potGlowA > 0.001f || potGlowKick > 0.001f; if (potGlow.gameObject.activeSelf != on) potGlow.gameObject.SetActive(on); if (!on) return;
            float swell = Motion.Reduce ? 0 : Mathf.Max(potGlowKick, potGlowPulse ? 0.5f + 0.5f * Mathf.Sin((float)SliceClock.Now * 3.2f) : 0), a = Mathf.Max(potGlowA, Motion.Reduce ? 0 : potGlowKick);
            var c = F["cook"]; potGlow.position = new Vector3(stage.Pot.position.x, 0.02f, stage.Pot.position.z); potGlow.localScale = Vector3.one * c.F("potGlowM") * (1 + 0.14f * swell); stage.Tint(potGlow, "tap_ring", new Color(1, 0.93f, 0.80f, a * Mathf.Lerp(0.72f, 1, swell)));
        }

        IEnumerator CookTogether()
        {
            if ((stage.Pot.position - stage.Place("potCook")).magnitude > 0.1f) yield return PlacePot("potCook"); if (stage.Tomato.gameObject.activeSelf || stage.Chili.gameObject.activeSelf) { stage.Chili.gameObject.SetActive(true); stage.Chili.localScale = Vector3.one; Stranger.Look = stage.Pot.position; Stranger.Play(Move.Give); yield return IntoPot(); } stage.Soup.gameObject.SetActive(true);
            sound.Bubble(true); Vector3 overPot = stage.Pot.position + Vector3.up * 0.2f; Stranger.Look = Me.Look = overPot; Stranger.Lean = 16; Stranger.HandR = new Vector3(0.16f, 0.34f, 0.5f); Me.HandR = new Vector3(0.05f, 0.36f, 0.46f); Me.Lean = 9;
            var cfg = balance.rhythm; var s = new RhythmSession(cfg); double beat = s.BeatSec, phrase = beat * cfg.beatsPerPhrase, lead = cfg.leadInBeats * beat, preview = cfg.previewBeats * beat; int n = cfg.beatsPerPhrase; var look = F["cook"];
            hisLane = new RhythmLane(ui, () => Stranger.HeadAt, look["strangerRing"], look, n); myLane = new RhythmLane(ui, BelowPot, look["playerRing"], look, n); AddSpot("tap_pot", stage.Pot, 16, 0.12f, false); cues.Clear(); focusLost = false;
            for (int d = 0; d < cfg.demoRounds; d++) yield return CookDemo(s, phrase, preview, n);

            double start = SliceClock.Music + look.F("afterDemoSec") + lead; bool counting = true, shot = false; cues.Add(RhythmScore.LeadIn(cfg, start));
            for (int r = cfg.demoRounds; r < s.RoundCount; r++)
            {
                s.BeginRound(); var hit = new bool[n]; var row = new SliceLogs.RhythmRow { beats = s.Beats }; int tapped = 0, nodded = 0; bool glanced = false, back = false; double tookOver = s.Beats.Contains(n - 1) ? phrase - beat + 0.3 : phrase - preview; cues.Add(RhythmScore.Round(cfg, s.Beats, start));
                while (true)
                {
                    double now = SliceClock.Music, t = now - start, tp = t - phrase; if (t >= 2 * phrase - cfg.hitWindowSec - 0.02 && r < s.RoundCount - 1 || t >= 2 * phrase) break;
                    if (focusLost)
                    {
                        cues.Clear(); sound.StopSfx(); while (!Application.isFocused) yield return null; focusLost = false; sound.Bubble(true); s.RestartRound(); Array.Clear(hit, 0, n); row.offsetsMs.Clear(); tapped = nodded = 0; glanced = back = false; counting = true;
                        start = SliceClock.Music + 0.2 + lead; cues.Add(RhythmScore.LeadIn(cfg, start)); cues.Add(RhythmScore.Round(cfg, s.Beats, start)); continue;
                    }
                    PlayCues(); bool leading = t < 0 && counting, hisTurn = t < phrase, lit = RhythmCue.PlayersTurn(t, phrase, preview); Doing = leading ? "lead" : hisTurn ? "stranger" : "response";
                    if (!back) { back = true; Stranger.Look = Me.Look = overPot; }
                    if (leading) while (nodded < cfg.leadInBeats && t + lead >= nodded * beat) { nodded++; Stranger.Play(Move.Beat); potGlowKick = 1; }
                    if (hisTurn && tapped < s.Beats.Length && t >= s.Beats[tapped] * beat - WindUp) { Stranger.Play(Move.Tap); tapped++; }
                    if (!glanced && t >= tookOver) { glanced = true; Stranger.Look = Me.HeadAt; }
                    if (TappedPot())
                    {
                        var press = tp >= -cfg.hitWindowSec - 1e-6 ? s.Press(tp) : default; if (tp >= -cfg.hitWindowSec) row.offsetsMs.Add((int)Math.Round(press.OffsetSec * 1000)); TapPot(press.Hit); if (press.Hit) { hit[press.Beat] = true; myLane.Pop(press.Beat); }
                    }
                    NextTap = s.Beats.Where(b => !hit[b] && tp <= b * beat + cfg.hitWindowSec).Select(b => start + phrase + b * beat).DefaultIfEmpty(-1).First();
                    if (hisLane.Shown != (t < tookOver && !leading)) hisLane.Show(!hisLane.Shown); if (myLane.Shown != lit) myLane.Show(lit); PotGlow(lit || leading && Motion.Reduce);
                    for (int i = 0; i < n; i++) { bool want = s.Beats.Contains(i); if (hisLane.Shown) hisLane.Set(i, want, t >= i * beat, false, -1); if (lit) myLane.Set(i, want, hit[i], !hit[i] && tp > i * beat + cfg.hitWindowSec, RhythmCue.Approach(tp, i * beat, preview)); }
                    stage.Steam.Rate = Mathf.Lerp(2, 9, Mathf.InverseLerp(0.4f, 1, (float)s.Aroma)); if (!shot && r == cfg.demoRounds + 1 && !hisTurn && s.Hits >= 1) { shot = true; Moment("拍4_換你敲鍋"); } yield return null;
                }
                row.hits = s.Hits; counting = false; logs.rhythm.Add(row); s.EndRound(); start += 2 * phrase;
            }
            NextTap = -1; cues.Clear(); hisLane.Show(false); myLane.Show(false); PotGlow(false); logs.aroma = Math.Round(s.Aroma, 4); Doing = "serve"; ui.ClearIcons(); DropSpots(); sound.Bubble(false); Stranger.Play(Move.Smile); stage.Steam.Puff(8); yield return Wait(0.9f); yield return ServeAndEat(); flow.Complete();
        }

        // 示範輪：陌生人敲一句，看向玩家、手朝鍋子攤開，等玩家敲。什麼時候敲都算對，不算香氣
        IEnumerator CookDemo(RhythmSession s, double phrase, double preview, int n)
        {
            var cfg = balance.rhythm; double beat = s.BeatSec, start = SliceClock.Music + 0.6; Vector3 overPot = stage.Pot.position + Vector3.up * 0.2f; s.BeginRound(); var hit = new bool[n]; var row = new SliceLogs.RhythmRow { beats = s.Beats, demo = true }; int tapped = 0; double yours = phrase - preview, waited = 0; bool asked = false; var wait = new DemoWait(cfg); var hint = new HintTimer(F["hints"].ToObject<HintsConfig>(), 4); var top = HintLevel.None;
            cues.Add(RhythmScore.Demo(cfg, s.Beats, start)); hisLane.Show(true);
            while (s.Left > 0)
            {
                if (focusLost) { while (!Application.isFocused) yield return null; focusLost = false; if (!asked) { cues.Clear(); start = SliceClock.Music + 0.6; tapped = 0; cues.Add(RhythmScore.Demo(cfg, s.Beats, start)); } }
                PlayCues(); double t = SliceClock.Music - start; if (tapped < s.Beats.Length && t >= s.Beats[tapped] * beat - WindUp) { Stranger.Play(Move.Tap); tapped++; }
                if (!asked && t >= yours) { asked = true; demoTapAt = SliceClock.Music; hisLane.Show(false); myLane.Show(true); PotGlow(true); Side(OfferPot()); }
                Doing = asked ? "try" : "demo";
                if (TappedPot())
                {
                    var press = asked ? s.Press(0) : default; TapPot(press.Hit); if (press.Hit) { hit[press.Beat] = true; myLane.Pop(press.Beat); Stranger.Look = overPot; Stranger.Play(Move.Beat); wait.Tap(); hint.ValidInput(); PotGlow(true); demoTapAt = SliceClock.Music; if (s.Left == 1) Moment("拍4_示範敲到一下"); }
                }
                else if (asked)
                {
                    waited += dt; var level = hint.Tick(dt, true); if (level > top) top = level; var lb = logs.beats[logs.beats.Count - 1];
                    if (level == HintLevel.Open) potGlowKick = 1; else if (level == HintLevel.Gentle) { lb.hintGentle++; PotGlow(true, true); } else if (level == HintLevel.Point) lb.hintPoint++; else if (level == HintLevel.Icon) { lb.hintIcon++; ui.Icon("g_point", PotIconAt, 9, new Vector2(-10, 0), null, 5).Pop = 1; }
                    var call = wait.Tick(dt); if (call == DemoCall.Retap) { Side(ShowOneTap()); } else if (call == DemoCall.GiveUp) break;
                }
                NextTap = asked ? demoTapAt + 0.9 : -1;
                for (int i = 0; i < n; i++) { bool want = s.Beats.Contains(i); if (hisLane.Shown) hisLane.Set(i, want, t >= i * beat, false, -1); if (myLane.Shown) myLane.Set(i, want, hit[i], false, -1); } if (!asked && t > beat * 0.5 && t < beat) Moment("拍4_示範"); if (asked && t > yours + 0.7 && s.Left == s.Beats.Length) Moment("拍4_等你敲"); yield return null;
            }
            NextTap = -1; row.demoTaps = s.Beats.Length - s.Left; row.byStranger = s.Left > 0;
            if (row.byStranger) { Stranger.Look = overPot; foreach (int b in s.Beats) if (!hit[b]) { Stranger.Play(Move.Tap); yield return Wait(WindUp); sound.Play("pot_tap_stranger"); hit[b] = true; myLane.Set(b, true, true, false, -1); yield return Wait((float)beat - WindUp); } }      // 替玩家敲完，照常往下
            logs.rhythm.Add(row); logs.waits.Add(new SliceLogs.WaitRow { beat = 4, step = "demo", sec = Math.Round(waited, 2), hint = top.ToString(), byStranger = row.byStranger }); s.EndRound(); yield return Wait(0.35f); myLane.Show(false); PotGlow(false);
        }
        Vector3 PotIconAt() => stage.Pot.position + Vector3.up * 0.1f;
        void TapPot(bool hit)
        {
            Me.Play(Move.Tap); if (hit) { sound.Play("pot_tap_player"); sound.Play("pot_bubble_match"); stage.Steam.Puff(4); } else { sound.Play("pot_tap_off"); stage.Steam.Puff(1); } var lb = logs.beats[logs.beats.Count - 1]; if (lb.firstValidInput < 0) lb.firstValidInput = SliceClock.Now;
        }
        // 「換你」：看向玩家，空著的手朝鍋子攤開約 0.6 秒
        IEnumerator OfferPot() { Stranger.Look = Me.HeadAt; var rest = Stranger.HandR; Stranger.HandR = Stranger.Root.InverseTransformPoint(stage.Pot.position + Vector3.up * 1.0f); Stranger.Lean = 30; yield return Wait(F["cook"].F("offerSec")); Stranger.HandR = rest; Stranger.Lean = 16; }
        IEnumerator ShowOneTap() { Stranger.Look = stage.Pot.position + Vector3.up * 0.2f; yield return Wait(0.35f); Stranger.Play(Move.Tap); yield return Wait(WindUp); sound.Play("pot_tap_stranger"); yield return Wait(0.35f); yield return OfferPot(); }
    }
}
