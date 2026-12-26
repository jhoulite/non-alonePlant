using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Slice
{
    public enum Route { Full, Far, LeaveCards, Idle, Skip, Join }

    // 自動試玩：只移動滑鼠位置、按左鍵，走的是和玩家一樣的輸入。
    public sealed class AutoPlayer
    {
        readonly SliceGame game; readonly Route route; readonly string outDir; readonly System.Random rng = new System.Random(77); double next; int phase; Vector2 at = new Vector2(0.5f, 0.5f);
        public readonly List<string> Shots = new List<string>(), Clicks = new List<string>(); public bool Done; public string LeaveAt; public double LeftAt = -1, StoodAt = -1;
        public AutoPlayer(SliceGame game, Route route, string outDir) { this.game = game; this.route = route; this.outDir = outDir; game.Input.Scripted = true; }

        static readonly string[] Order = { "seat_near", "log", "fire", "pot", "bowl", "keepsake" };
        string Choose(Dictionary<string, Vector2> t)
        {
            if (LeaveAt != null && LeftAt < 0 && Stage() == LeaveAt && t.ContainsKey("btn:leave")) return "btn:leave";
            if (route == Route.Idle || LeftAt >= 0) return null; if (route == Route.Far) return t.ContainsKey("seat_far") ? "seat_far" : null; if (route == Route.Join && t.ContainsKey("seat_far")) return "seat_far"; if (route == Route.Join && game.Flow.Far) return game.Flow.Current >= Beat.Cook && t.ContainsKey("seat_near") ? "seat_near" : null; if (t.ContainsKey("panel:skip")) return "panel:skip"; if (route == Route.Skip && game.Flow.CanSkip) return "btn:settings";
            if (t.ContainsKey("wheel:ask")) return "wheel:ask"; if (t.ContainsKey("question")) return "btn:gesture"; foreach (var n in Order) if (t.ContainsKey(n)) return n;
            if (route == Route.Full && game.CardStep == "think" && t.ContainsKey("raise:0") && raisedTurn != game.Cards.Records.Count) { raisedTurn = game.Cards.Records.Count; if (rng.NextDouble() < 0.6) { var own = t.Keys.Where(k => k.StartsWith("raise:")).ToArray(); return own[rng.Next(own.Length)]; } }      // 有時候抬高一張牌
            if (t.ContainsKey("pair")) return "pair"; var cards = t.Keys.Where(k => k.StartsWith("card:")).ToArray(); if (cards.Length > 0) return t.ContainsKey("btn:main") ? "btn:main" : cards[rng.Next(cards.Length)]; return t.ContainsKey("btn:main") ? "btn:main" : null;
        }
        string Stage() => game.Flow.Current == Beat.Cook ? "cook:" + game.Doing : game.Flow.Current == Beat.Cards ? "cards:" + (game.CardStep == "" ? "table" : (game.CurrentDrawer == Actor.Player && game.CardStep == "think" ? "myturn" : game.CardStep)) : game.Flow.Current.ToString();

        int ticks, shut; public float ShutRatio => ticks == 0 ? 0 : shut / (float)ticks;
        public void Tick(float dt)
        {
            ticks++; if (game.Stage.Cast[Actor.Stranger].EyesOpen < 0.3f) shut++;
            if (LeftAt >= 0 && StoodAt < 0 && game.Stage.Cast[Actor.Player].Standing) StoodAt = SliceClock.Now;
            if (phase == 1) { game.Input.Script(at, true); phase = 2; return; } if (phase == 2) { game.Input.Script(at, false); phase = 0; return; } game.Input.Script(at, false);
            bool leaveNow = LeaveAt != null && LeftAt < 0 && Stage() == LeaveAt; if (!leaveNow && LeftAt < 0 && route != Route.Idle && game.NextTap > 0) { if (SliceClock.Music >= game.NextTap + jitter) { at = game.Targets()["tap_pot"]; jitter = (rng.NextDouble() - 0.5) * 0.16; Clicks.Add("tap_pot"); Press(); } return; }
            if (game.Flow.Current == Beat.Arrive && SliceClock.Now < 6.2 && LeaveAt == null) return; var t = game.Targets(); if (SliceClock.Now < next && !leaveNow) return; var g = Choose(t); if (g == null) return; at = t[g]; Clicks.Add(g); next = SliceClock.Now + (g.StartsWith("card") ? 0.9 : 1.3); if (g == "btn:leave") LeftAt = SliceClock.Now; Press();
        }
        int raisedTurn = -1; double jitter; void Press() { game.Input.Script(at, false); phase = 1; }
        public void OnMoment(string name) { if (outDir == null || Shots.Contains(name)) return; Shots.Add(name); game.StartCoroutine(Capture(name)); }
        IEnumerator Capture(string name)
        {
            game.Hold = true; yield return null; yield return new WaitForEndOfFrame(); var tex = ScreenCapture.CaptureScreenshotAsTexture(); Directory.CreateDirectory(outDir); File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG()); Object.Destroy(tex); game.Hold = false;
        }
        public System.Action OnFinished; public void Finished() { Done = true; OnFinished?.Invoke(); }
    }
}
