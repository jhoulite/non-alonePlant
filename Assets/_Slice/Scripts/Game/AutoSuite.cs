using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Slice
{
    // 連續跑很多次自動試玩並檢查結果。只在檢查時用。
    public sealed class AutoSuite
    {
        public sealed class Job { public Route Route; public Beat From; public string LeaveAt; public int Seed; public string Shots; }
        static readonly HashSet<string> Quiet = new HashSet<string> { "card_gather", "footstep", "keepsake_down", "ui_tap", "sit_down" };      // 離開之後只准出現這些聲音
        readonly SliceGame game; readonly Queue<Job> jobs; Job now; int soundsBefore; public readonly List<string> Results = new List<string>(), Logs = new List<string>(); public bool Done; public int Failed;

        public AutoSuite(SliceGame game, IEnumerable<Job> jobs, int steps) { this.game = game; this.jobs = new Queue<Job>(jobs); game.Steps = steps; Next(); }
        public static List<Job> LeaveEverywhere() => new[] { "Arrive", "Firewood", "Ask", "cook:demo", "cook:try", "cook:lead", "cook:stranger", "cook:response", "cook:serve", "cards:table", "cards:demo", "cards:pair", "cards:turnShift", "cards:think", "cards:reach", "cards:hold", "cards:pull", "cards:quiet", "cards:place", "cards:myturn", "cards:flip", "Farewell" }
            .Select((s, i) => new Job { Route = Route.LeaveCards, LeaveAt = s, Seed = 100 + i, From = s.StartsWith("cook") ? Beat.Cook : s.StartsWith("cards") ? Beat.Cards : (Beat)System.Enum.Parse(typeof(Beat), s) }).ToList();

        public static List<Job> Others() => new List<Job> { new Job { Route = Route.Full, From = Beat.Arrive, Seed = 1 }, new Job { Route = Route.Full, From = Beat.Arrive, Seed = 2 }, new Job { Route = Route.Far, From = Beat.Arrive, Seed = 3 }, new Job { Route = Route.Skip, From = Beat.Arrive, Seed = 4 }, new Job { Route = Route.Join, From = Beat.Arrive, Seed = 5 }, new Job { Route = Route.Idle, From = Beat.Firewood, Seed = 6 } };

        void Next()
        {
            if (jobs.Count == 0) { Done = true; return; } now = jobs.Dequeue(); game.Hold = false; game.Sound.Played.Clear();
            game.Auto = new AutoPlayer(game, now.Route, now.Shots) { LeaveAt = now.LeaveAt, OnFinished = Check }; game.LessonSeen = false; game.Restart(now.From, now.Seed);
        }
        void Check()
        {
            var a = game.Auto; var log = game.Logs; var bad = new List<string>(); string name = now.Route + (now.LeaveAt == null ? "" : " leave@" + now.LeaveAt) + " seed" + now.Seed; Logs.Add(game.LastLog);
            if (game.Flow.Current != Beat.Ended) bad.Add("did not end"); if (log.beats.Last().beat != 6) bad.Add("last beat " + log.beats.Last().beat); if (!File.Exists(game.LastLog)) bad.Add("no log");
            if (now.LeaveAt != null)
            {
                if (a.LeftAt < 0) bad.Add("never left"); else { double wait = a.StoodAt - a.LeftAt; if (now.LeaveAt != "Arrive" && (a.StoodAt < 0 || wait > game.LeaveLimit)) bad.Add("stood after " + wait.ToString("0.00")); var after = game.Sound.Played.Where(p => p.time > a.LeftAt + 0.02).Select(p => p.name).Distinct().Where(n => !Quiet.Contains(n)).ToArray(); if (after.Length > 0) bad.Add("sounds after leaving: " + string.Join(",", after)); }
                bool cards = now.LeaveAt.StartsWith("cards:") && now.LeaveAt != "cards:table" && now.LeaveAt != "cards:demo" && now.LeaveAt != "cards:flip"; if (cards && (log.cardShow.Count == 0 || log.cardShow.Last().type != "dissolved")) bad.Add("no dissolved"); if (now.LeaveAt != "cards:flip" && game.GhostShown) bad.Add("ghost shown"); if (log.leaveBeat < 0) bad.Add("leave not logged");
            }
            if (a.ShutRatio > 0.15f) bad.Add("stranger eyes shut " + (a.ShutRatio * 100).ToString("0") + "%");
            var skipped = log.beats.Where(b => b.skipped).Select(b => b.beat).ToArray(); if (now.Route == Route.Full && (skipped.Length > 0 || log.beats.Count != 6 || log.loser == null || log.rhythm.Count == 0)) bad.Add("full: beats " + log.beats.Count + " skipped " + skipped.Length + " loser " + log.loser);
            if (now.Route == Route.Far && (!log.satFar || log.draws.Count > 0 || log.farewellChoice != "none")) bad.Add("far: took part"); if (now.Route == Route.Skip && (skipped.Length == 0 || log.draws.Count > 0)) bad.Add("skip: skipped " + skipped.Length + " draws " + log.draws.Count); if (now.Route == Route.Idle && (log.beats.Count != 5 || skipped.Length > 0 || log.draws.Count > 0)) bad.Add("idle: beats " + log.beats.Count + " draws " + log.draws.Count); if (now.Route == Route.Join && (!log.satFar || log.draws.Count == 0)) bad.Add("join: never played cards");
            if (bad.Count > 0) Failed++; Results.Add((bad.Count == 0 ? "ok   " : "FAIL ") + name + (bad.Count == 0 ? "" : " : " + string.Join("; ", bad))); Next();
        }
    }
}
