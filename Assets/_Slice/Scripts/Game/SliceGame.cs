using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Slice
{
    // 導演：把規則、演出、介面接起來。每一拍的內容在 SliceGame.Beats.cs 與 SliceGame.Cards.cs。
    public sealed partial class SliceGame : MonoBehaviour
    {
        public SliceLibrary library;
        public static SliceGame Instance { get; private set; }

        Balance balance; JToken F; Stage stage; Ui ui; SliceAudio sound; FirePower power; PlayerHandView hand; SliceFlow flow; SliceLogs logs; HintTimer hints, cardHints; System.Random rng;
        public readonly SliceInput Input = new SliceInput(); [NonSerialized] public AutoPlayer Auto; public SliceFlow Flow => flow; public SliceLogs Logs => logs; public Stage Stage => stage; public SliceAudio Sound => sound; public Ui Ui => ui;
        Routine main; readonly List<Routine> side = new List<Routine>(); float dt; bool focusLost, gaveUp, over; int volume = 2; string clicked, gesture; bool wheelDrag; public string LastLog; public int Steps = 1; public bool Hold; [NonSerialized] public AutoSuite Suite; public string Doing = ""; public Actor CurrentDrawer { get; private set; } public float LeaveLimit => balance.check.leaveResponseSec;
        Puppet Me => stage.Cast[Actor.Player]; Puppet Stranger => stage.Cast[Actor.Stranger]; Puppet Grandpa => stage.Cast[Actor.Grandpa];

        void Awake()
        {
            Instance = this; Application.runInBackground = true; Application.targetFrameRate = 60; balance = Balance.Parse(library.balance.text); var fire = JsonConvert.DeserializeObject<FireConfig>(library.fire.text); power = new FirePower(fire, 7);
            stage = new Stage(library, power); F = stage.Flow; sound = new SliceAudio(library, fire, power, stage.Campfire.position); ui = new Ui(library, stage.Layout, stage.Cam); Input.View = stage.Cam; hand = new PlayerHandView(ui, stage.Layout["playerHand"], F["raise"], F["cardEdge"]); arc = new DrawArc(ui, F["drawArc"]);
            ring = Stage.Quad("HoverRing", library.Mat("Soft")); ring.rotation = Quaternion.Euler(90, 0, 0); foreach (var p in stage.Cast.Values) p.Footstep = () => sound.Play("footstep"); Restart(Beat.Arrive, Environment.TickCount);
        }

        // 從某一拍開始（自動試玩用）；平常都從拍 1
        public void Restart(Beat from, int seed, bool far = false)
        {
            main?.Cancel(); cues.Clear(); PotGlow(false); StopRaise(); side.Clear(); foreach (var q in loose.Concat(gathering)) if (q != null) Destroy(q.gameObject); loose.Clear(); gathering.Clear(); bobs.Clear(); openAt = -1; glowAt = null; spots.Clear(); ui.ClearIcons(); ui.HideAll(); ui.Line(null); stage.Reset(); stage.ClearPile(); stage.Steam.Clear(); sound.StopSfx(); hand.Set(new int[0]); hand.Visible = false; over = false; focusLost = false; cards = null; GhostShown = false; CardStep = ""; Doing = "";
            SliceClock.Reset(); flow = new SliceFlow(); rng = new System.Random(seed); logs = new SliceLogs { seed = seed }; stage.Light.SetDark(Dusk(from), true); stage.Light.SetBoost(1, 0); sound.Near = 0.3f; stage.Pot.position = stage.Place("potStart"); stage.Tomato.position = stage.Place("tomato"); stage.Chili.position = stage.Place("chili"); stage.Keepsake.position = stage.Place("keepsakeStart"); for (int i = 0; i < 3; i++) stage.Logs[i].position = stage.Place("logs") + new Vector3(i == 2 ? 0 : (i - 0.5f) * 0.14f, i == 2 ? 0.095f : 0, 0.02f * i);
            foreach (var p in stage.Cast.Values) { p.Root.gameObject.SetActive(true); p.Shadow.gameObject.SetActive(true); p.SetStanding(false); p.WalkSpeed = 0; p.StopMove(); p.ResetBlink(); p.LegReach = 1; p.EyesClosed = false; p.CardHand = -1; p.Root.position = stage.Seat(p.Actor); p.Face(stage.SeatLook(p.Actor)); Idle(p); }
            Grandpa.Root.position = stage.Place("grandpaDoze"); Grandpa.Face(Vector3.zero); Grandpa.EyesClosed = true; stage.Rig.Cut("walk"); ui.Fade(1, 0.01f); ui.Show("leave", true); ui.Show("settings", true); ui.Show("gesture", true);
            if (from > Beat.Arrive) { flow.Sit(far); while (flow.Current < from) flow.Complete(); if (far) { Me.Root.position = stage.Place("farSeat"); Me.Face(Vector3.zero); } stage.Rig.Cut(far ? "far" : "sit"); sound.Near = far ? 0.55f : 1; ui.Fade(0, 0.3f); }
            foreach (var p in stage.Cast.Values) p.Snap(); main = new Routine(Play());
        }
        float Dusk(Beat b) => (float)F["light"]["duskAtBeat"][Mathf.Clamp((int)b, 1, 6) - 1];

        void Update()
        {
            var r = Frame.For(Screen.width, Screen.height); if (r != stage.Cam.rect) { stage.Rig.Fit(r); ui.Fit(r); }
            if (Hold) return; SliceClock.RealTime = Steps == 1; SliceClock.TickAudio(Time.unscaledDeltaTime); float step = Steps == 1 ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 1f / 60;
            for (int i = 0; i < Steps && !Hold; i++) Step(step);
        }
        void OnApplicationQuit() { if (!over && Auto == null && logs != null && logs.beats.Count > 0) { CloseBeat(false); logs.Save(LogDir); } }      // 玩到一半關掉也留下紀錄
        void OnApplicationFocus(bool on) { if (!on && !Input.Scripted) focusLost = true; }

        public void Advance(float sec) { SliceClock.RealTime = false; for (float t = 0; t < sec; t += 1f / 60) Step(1f / 60); }      // 檢查用：一次走完一段時間
        public PlayerHandView Hand => hand; public int Selected => selected; public Transform RingView => ring;
        void Step(float d)
        {
            dt = d; SliceClock.Tick(d); power.Tick(d); Auto?.Tick(d); Input.Tick(); Route(); StepHand();
            main.Step(); for (int i = 0; i < side.Count; i++) side[i].Step(); side.RemoveAll(r => r.Done);
            float since = (float)(SliceClock.Now - openAt); if (openAt >= 0 && since > (Motion.Reduce || glowAt.HasValue ? OpenGlowSec : OpenRiseSec)) StopBob();      // 開頭那一次做完就停
            foreach (var b in bobs) if (!Motion.Reduce) { var p = b.t.position; p.y = b.y + (openAt >= 0 ? 0.12f * Mathf.Sin(since / OpenRiseSec * Mathf.PI) : 0.045f * (1 + Mathf.Sin((float)SliceClock.Now * 3.2f))); b.t.position = p; }
            TickPotGlow(); stage.Tick(d); hand.Tick(d); arc.Tick(d); ui.SkipRow = flow.CanSkip; ui.Tick(d); sound.Tick(d); clicked = null; gesture = null;
        }

        // ---- 輸入 ----
        sealed class Spot { public string Name; public Func<Vector3> At; public float R; public Vector3 Ground; public bool Ring; }
        readonly List<Spot> spots = new List<Spot>(); readonly List<(Transform t, float y)> bobs = new List<(Transform, float)>(); Transform ring; float ringA; double openAt = -1; Vector3? glowAt; const float OpenRiseSec = 1.8f, OpenGlowSec = 3;
        void AddSpot(string name, Transform t, float radiusH, float up = 0.1f, bool showRing = true) { spots.RemoveAll(s => s.Name == name); spots.Add(new Spot { Name = name, At = () => t.position + Vector3.up * up, R = radiusH, Ring = showRing }); }
        void AddSpot(string name, Func<Vector3> at, float radiusH) { spots.RemoveAll(s => s.Name == name); spots.Add(new Spot { Name = name, At = at, R = radiusH }); }
        void DropSpots(params string[] names) => spots.RemoveAll(s => names.Length == 0 || names.Contains(s.Name));
        Spot SpotAt(Vector2 pos)
        {
            Spot best = null; float bd = 1e9f;
            foreach (var s in spots) { var v = stage.Rig.View(s.At()); var d = new Vector2((v.x - pos.x) * 100 * ui.Aspect, (v.y - pos.y) * 100).magnitude / s.R; if (d <= 1 && d < bd) { bd = d; best = s; } }
            return best;
        }
        bool Clicked(string name) => clicked == name;
        bool Main => clicked == "btn:main";
        bool OverUi => ui.WheelOpen || ui.PanelOpen || ui.ButtonAt(Input.Pos) != null;

        void Route()
        {
            if (over) { if (Input.Pressed && ui.FadeNow > 0.98f && Auto == null) Restart(Beat.Arrive, Environment.TickCount); return; }
            if (Input.Pressed && ui.ButtonAt(Input.Pos) == "leave") { ui.Btn("leave").Pulse = 1; Leave(); return; }      // 離開永遠一下就有效，不管開著什麼
            if (Input.Cancel) { if (ui.WheelOpen) { ui.WheelOpen = false; ui.WheelHover = -1; } else if (ui.PanelOpen) ui.PanelOpen = false; else { drawPress.Cancel(); pairPress.Cancel(); } return; }      // Esc 只取消，不會離開
            var hover = OverUi ? null : SpotAt(Input.Pos); Vector3? glow = hover != null && hover.Ring ? hover.At() : glowAt.HasValue ? glowAt : Motion.Reduce && bobs.Count > 0 ? bobs[(int)(SliceClock.Now / 1.6) % bobs.Count].t.position : (Vector3?)null; ringA = Mathf.MoveTowards(ringA, glow.HasValue ? 1 : 0, dt * 6); if (glow.HasValue) { ring.position = new Vector3(glow.Value.x, 0.02f, glow.Value.z); ring.localScale = Vector3.one * (glowAt.HasValue ? 1.75f : 0.95f); } stage.Tint(ring, "tap_ring", new Color(1, 0.88f, 0.66f, 0.75f * ringA));
            if (ui.WheelOpen)
            {
                bool onButton = ui.ButtonAt(Input.Pos) == "gesture"; ui.WheelHover = onButton ? -1 : ui.WheelAt(Input.Pos);      // 手勢鈕本身落在轉盤範圍裡，放開在鈕上不算選
                bool pick = wheelDrag ? Input.Released : Input.Pressed; if (!pick) return; 
                if (ui.WheelHover >= 0) SendGesture(ui.WheelHover); else if (wheelDrag && onButton) { wheelDrag = false; return; } else logs.gestures.Add(new SliceLogs.GestureRow { time = SliceClock.Now, beat = (int)flow.Current, gesture = "", sent = false });
                ui.WheelOpen = false; ui.WheelHover = -1; return;
            }
            if (Input.GestureKey >= 0 && ui.Btn("gesture").On) SendGesture(Input.GestureKey);
            if (Input.Action && ui.Btn("main").On) clicked = "btn:main"; if (!Input.Pressed) return;
            if (ui.PanelOpen) { int row = ui.PanelRow(Input.Pos); if (row == 0) stage.Light.ReduceMotion = !stage.Light.ReduceMotion; else if (row == 1) { volume = (volume + 2) % 3; sound.Master = volume == 0 ? 0 : volume == 1 ? 0.45f : 1; } else if (row == 2) { ui.PanelOpen = false; sound.Play("ui_tap"); Skip(); return; } else ui.PanelOpen = false; ui.PanelText(stage.Light.ReduceMotion, volume); return; }
            var b = ui.ButtonAt(Input.Pos);
            if (b != null)
            {
                ui.Btn(b).Pulse = 1; clicked = "btn:" + b;
                switch (b)
                {
                    case "settings": ui.PanelOpen = true; ui.PanelText(stage.Light.ReduceMotion, volume); break;
                    case "gesture": ui.WheelOpen = true; wheelDrag = true; break;
                }
                return;
            }
            var s = SpotAt(Input.Pos); if (s != null) clicked = s.Name;
        }
        void SendGesture(int i)
        {
            gesture = Ui.Gestures[i]; sound.Play("ui_tap"); logs.gestures.Add(new SliceLogs.GestureRow { time = SliceClock.Now, beat = (int)flow.Current, gesture = gesture, sent = true });
            Me.Play(new[] { Move.Nod, Move.Point, Move.Give, Move.Ask, Move.Bow, Move.Smile }[i], Stranger.HeadAt); Bubble(Me, "g_" + gesture); if (cards == null || cards.Over) Side(Answer(gesture));
        }
        // 沒有特別意義的手勢，陌生人也會溫和地回一下
        IEnumerator Answer(string g)
        {
            yield return Wait(0.7f); if (Stranger.Moving || !Stranger.Root.gameObject.activeSelf || Stranger.WalkSpeed > 0) yield break; Stranger.Look = Me.HeadAt; Stranger.Play(g == "bow" ? Move.Bow : g == "smile" ? Move.Smile : Move.Nod);
        }
        void Bubble(Puppet who, string icon, float sec = 1.8f) { ui.Icon("dot", () => who.HeadTop, 10.5f, new Vector2(0, 4.5f), Plate, sec).Pop = 1; ui.Icon(icon, () => who.HeadTop, 6.6f, new Vector2(0, 4.5f), null, sec).Pop = 1; }
        static readonly Color Plate = new Color(0.10f, 0.09f, 0.09f, 0.85f);

        // 自動試玩讀的：現在畫面上點得到什麼
        public Dictionary<string, Vector2> Targets()
        {
            var d = new Dictionary<string, Vector2>(); if (over) return d;
            if (ui.WheelOpen) { foreach (var g in Ui.Gestures) d["wheel:" + g] = ui.WheelPos(g); return d; } if (ui.PanelOpen && ui.SkipRow) d["panel:skip"] = ui.PanelPos(2);
            foreach (var n in new[] { "leave", "settings", "gesture", "main" }) if (ui.Btn(n).On) d["btn:" + n] = ui.ButtonPos(n);
            foreach (var s in spots) d[s.Name] = stage.Rig.View(s.At()); if (CardStep == "pair" && hand.PairKind >= 0) for (int i = 0; i < hand.Count; i++) d[i == 0 ? "pair" : hand.InPair(i) ? "pair2" : "own:" + i] = hand.VisiblePoint(i); if (CanRaise) for (int i = 0; i < hand.Count; i++) d["raise:" + i] = hand.VisiblePoint(i); if (openFan != null) for (int i = 0; i < openFan.Count; i++) d["card:" + i] = stage.Rig.View(openFan.VisiblePoint(i)); return d;
        }

        // ---- 流程 ----
        IEnumerator Play()
        {
            while (flow.Current != Beat.Ended)
            {
                var b = flow.Current; hints = new HintTimer(F["hints"].ToObject<HintsConfig>(), (int)b); cardHints = new HintTimer(balance.hints, (int)b); logs.beats.Add(new SliceLogs.BeatRow { beat = (int)b, start = SliceClock.Now }); stage.Light.SetDark(Dusk(b)); stage.Rig.Go(b == Beat.Arrive ? "walk" : b == Beat.Farewell ? flow.Far ? "farewellFar" : "farewell" : flow.Far ? "far" : "sit"); Doing = b.ToString();
                yield return b == Beat.Arrive ? Arrive() : b == Beat.Farewell ? Farewell() : flow.Far ? FarBeat(b) : b == Beat.Firewood ? Firewood() : b == Beat.Ask ? AskForChili() : b == Beat.Cook ? CookTogether() : CardTable(); CloseBeat(false);
            }
            over = true; ui.HideAll(); LastLog = logs.Save(Auto == null ? LogDir : Path.Combine(LogDir, "自動試玩")); Auto?.Finished();
        }
        public static string LogDir => Path.Combine(Application.persistentDataPath, "SliceLogs");
        void CloseBeat(bool skipped) { var r = logs.beats[logs.beats.Count - 1]; if (r.end > 0) return; r.end = SliceClock.Now; r.skipped = skipped; r.longPauses = hints.LongPauses(balance.log.longPauseSec) + cardHints.LongPauses(balance.log.longPauseSec); }

        void Interrupt() { main.Cancel(); NextTap = -1; cues.Clear(); PotGlow(false); StopRaise(); side.Clear(); sound.StopSfx(); ui.ClearIcons(); ui.Line(null); ui.Show("main", false); ui.WheelOpen = ui.PanelOpen = false; spots.Clear(); StopBob(); openFan = null; foreach (var p in stage.Cast.Values) p.StopMove(); }
        void Skip() { if (!flow.CanSkip) return; Interrupt(); CloseBeat(true); var from = flow.Current; if (cards != null && logs.loser == "") LogShow(cards.Leave()); if (from == Beat.Cards) PackCards(); foreach (var p in stage.Cast.Values) Idle(p); flow.Skip(); if (from == Beat.Firewood) foreach (var l in stage.Logs) if (l.position.y > 0.3f) l.gameObject.SetActive(false); main = new Routine(Play()); }
        void Leave()
        {
            if (flow.PlayerLeft || flow.Current >= Beat.Ended) return; Interrupt(); CloseBeat(false); logs.leaveBeat = (int)flow.Current; logs.leaveTime = SliceClock.Now; if (cards != null && logs.loser == "") LogShow(cards.Leave()); PackCards();
            foreach (var p in stage.Cast.Values) if (p.WalkSpeed <= 0 || p == Me) Idle(p); Me.WalkSpeed = 0; flow.Leave(); Side(LeaveMoment(logs.leaveBeat)); main = new Routine(Play());
        }
        IEnumerator LeaveMoment(int beat) { yield return Wait(0.45f); Moment("拍" + beat + "_離開當下");
        }

        // ---- 小工具 ----
        void Side(IEnumerator e) => side.Add(new Routine(e));
        static IEnumerator Wait(float sec) { double end = SliceClock.Now + sec; while (SliceClock.Now < end) yield return null; }
        IEnumerator Tween(float sec, Action<float> f) { float t = 0; while (t < 1) { t = Mathf.Min(1, t + dt / Mathf.Max(0.001f, sec)); f(Ease.Smooth(t)); if (t < 1) yield return null; } }
        IEnumerator Slide(Transform t, Vector3 to, float sec, float arc = 0) { var from = t.position; return Tween(sec, k => t.position = Vector3.Lerp(from, to, k) + Vector3.up * (arc * Mathf.Sin(k * Mathf.PI))); }
        void Bob(params Transform[] ts) { StopBob(); foreach (var t in ts) bobs.Add((t, t.position.y)); }
        void StopBob() { foreach (var b in bobs) if (b.t != null) { var p = b.t.position; p.y = b.y; b.t.position = p; } bobs.Clear(); openAt = -1; glowAt = null; foreach (var f in stage.Fans.Values) f.Bob = false; }

        IEnumerator PlayIn(float sec, string s) { yield return Wait(sec); sound.Play(s); }
        // 可以拿的東西自己輕輕起伏一次；減少動態時改成亮一圈
        IEnumerator RiseOnce(Transform t, Func<bool> stop) { yield return Wait(0.6f); if (stop()) yield break; if (Motion.Reduce) { Bob(t); yield return Wait(4); if (!stop()) StopBob(); yield break; } float y = t.position.y; for (float k = 0; k < 1 && !stop(); k += dt / 1.8f) { var p = t.position; p.y = y + 0.12f * Mathf.Sin(k * Mathf.PI); t.position = p; yield return null; } if (!stop()) { var p = t.position; p.y = y; t.position = p; } }
        sealed class Hint { public Transform[] Bobs = new Transform[0]; public Func<Vector3> PointAt; public string Icon; public Func<Vector3> IconAt; public Func<Vector3>[] IconsAt; public CardFan Fan; public bool Own; public Puppet Who; public Func<Vector3> Glow; public Ui.WorldIcon Mark; }      // Glow：不能動的東西（火堆）改成亮一圈；Mark：該點的是畫面上的圖示
        // 該點的那一樣東西動一次；減少動態時改成亮一圈。抽牌不用（Fan）；手上的對子本來就一直在動（Own）
        void Open(Hint h)
        {
            if (h.Fan != null || h.Own) return; StopBob(); if (h.Mark != null) { h.Mark.Pop = 1; ui.Icon("tap_ring", h.Mark.World, 13, h.Mark.OffsetH, null, OpenGlowSec); return; }
            if (h.Glow != null) glowAt = h.Glow(); else Bob(h.Bobs[0]); openAt = SliceClock.Now;
        }
        // 等玩家動。約 2 秒動一次、10 秒持續起伏、20 秒陌生人看或指、30 秒出現一次圖示，之後安靜；給了 giveUpSec 就由陌生人接手
        IEnumerator WaitPlayer(string step, Func<bool> done, Hint h, float giveUpSec = float.PositiveInfinity)
        {
            bool draw = h.Fan != null; var timer = draw ? cardHints : hints; if (!draw) timer.NewWait(); gaveUp = false; double start = SliceClock.Now; var row = logs.beats[logs.beats.Count - 1]; var top = HintLevel.None;      // 抽牌用平衡原本的 10／25／45，也不代抽
            void Quiet() { StopBob(); if (h.Mark != null) h.Mark.Bob = false; }
            void End(bool byStranger) { gaveUp = byStranger; if (!byStranger) { if (row.firstValidInput < 0) row.firstValidInput = SliceClock.Now; timer.ValidInput(); } Quiet(); logs.waits.Add(new SliceLogs.WaitRow { beat = row.beat, step = step, sec = Math.Round(SliceClock.Now - start, 2), hint = top.ToString(), byStranger = byStranger }); }
            while (true)
            {
                if (done()) { End(false); yield break; }
                bool busy = !draw && (Input.Pressed || gesture != null || ui.WheelOpen || ui.PanelOpen); if (busy && timer.Idle > 0) { timer.Touch(); Quiet(); }      // 玩家在做別的事：不算發呆，60 秒也重算
                if (timer.Idle > giveUpSec) { End(true); yield break; }
                var level = timer.Tick(dt, !busy); if (level > top) top = level;
                switch (level)
                {
                    case HintLevel.Open: Open(h); break;
                    case HintLevel.Gentle: row.hintGentle++; if (draw) h.Fan.Bob = true; else if (h.Mark != null) { h.Mark.Bob = true; if (Motion.Reduce) Open(h); } else { Bob(h.Bobs); if (h.Glow != null) glowAt = h.Glow(); } break;
                    case HintLevel.Point: row.hintPoint++; if (h.PointAt != null) { var w = h.Who ?? Stranger; w.Look = h.PointAt(); w.Play(Move.Point, h.PointAt()); } break;
                    case HintLevel.Icon: row.hintIcon++; if (h.Icon != null) foreach (var at in h.IconsAt ?? new[] { h.IconAt ?? h.PointAt }) ui.Icon(h.Icon, at, 9, h.Icon == "g_point" ? new Vector2(-10, 0) : new Vector2(0, 7), null, 5).Pop = 1; break;
                }
                yield return null;
            }
        }

        void Idle(Puppet p)
        {
            string k = Stage.Key(p.Actor); p.Lean = p.Standing ? 0 : (float)F["idleLean"][k]; p.Roll = p.Actor == Actor.Player && !p.Standing ? 6 : 0; p.Yaw = 0; p.CardHand = -1; p.HandL = p.HandR = null; p.Look = p.Standing ? (Vector3?)null : new Vector3(0, 0.35f, 0);
            var h = F["idleHands"][k]; if (h != null && !p.Standing) { p.HandL = h["L"].V3(); p.HandR = h["R"].V3(); }
        }
        IEnumerator Walk(Puppet p, params Vector3[] path)
        {
            float speed = (float)F["walkSpeed"]; p.WalkSpeed = speed;
            foreach (var to in path)
                while (true) { var d = to - p.Root.position; d.y = 0; if (d.magnitude < speed * dt + 0.01f) break; p.Root.position += d.normalized * speed * dt; p.Root.rotation = Quaternion.Slerp(p.Root.rotation, Quaternion.LookRotation(d), Ease.Follow(6, dt)); yield return null; }
            p.WalkSpeed = 0;
        }
        IEnumerator SitDown(Puppet p, Vector3 seat, Vector3 look)
        {
            var from = p.Root.position; var r0 = p.Root.rotation; var d = look - seat; d.y = 0; var r1 = Quaternion.LookRotation(d); yield return Tween(0.45f, k => { p.Root.position = Vector3.Lerp(from, seat, k); p.Root.rotation = Quaternion.Slerp(r0, r1, k); }); p.Lean = 38; p.Follow = 9; yield return Wait(0.28f); sound.Play("sit_down"); p.SetStanding(false); p.Follow = 5; Idle(p); yield return Wait(0.5f);
        }
        IEnumerator StandUp(Puppet p) { if (p.Standing) yield break; p.HandL = p.HandR = null; p.CardHand = -1; p.Lean = 36; p.Roll = 0; p.Yaw = 0; p.Follow = 12; yield return Wait(0.3f); p.SetStanding(true); p.Lean = 0; p.Follow = 5; yield return Wait(0.35f); }
        IEnumerator MomentIn(float sec, string name) { yield return Wait(sec); Moment(name); }
        void Moment(string name) => Auto?.OnMoment(name);
    }
}
