using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Slice
{
    // 第五版敲鍋（平衡「切片第五版數字」§2、UIUX §10-2）：第 1 輪示範不計時，後 4 輪提早一拍預告
    public class CookTests
    {
        static RhythmConfig V5() => Balance.Parse(System.IO.File.ReadAllText("Assets/_Slice/Config/slice_balance.json")).rhythm;      // 每次一份新的，測試可以改
        // late：每一下晚幾秒；demoTaps：示範輪敲幾下
        static RhythmSession Play(double late, int demoTaps, int timedFrom = 1)
        {
            var c = V5(); var s = new RhythmSession(c);
            for (int r = 0; r < s.RoundCount; r++) { s.BeginRound(); if (s.Demo) for (int i = 0; i < demoTaps; i++) s.Press(17 + 5 * i); else if (r >= timedFrom) foreach (int b in s.Beats.ToArray()) s.Press(b * s.BeatSec + late); s.EndRound(); }
            return s;
        }

        [Test] public void OnlyTheFirstRoundIsADemo() { var s = new RhythmSession(V5()); var demo = new List<bool>(); for (int r = 0; r < 5; r++) { s.BeginRound(); demo.Add(s.Demo); s.EndRound(); } Assert.AreEqual(new[] { true, false, false, false, false }, demo.ToArray()); }
        [Test] public void DemoTapsAreAlwaysRightWhateverTheTime()
        {
            var s = new RhythmSession(V5()); s.BeginRound(); var a = s.Press(4.123); var b = s.Press(27.9); Assert.IsTrue(a.Hit); Assert.AreEqual(0, a.Beat); Assert.IsTrue(b.Hit); Assert.AreEqual(2, b.Beat); Assert.AreEqual(0, s.Left); Assert.AreEqual(0, s.Hits, "not scored"); Assert.IsFalse(s.Press(28).Hit, "nothing left to fill");
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] public void TheDemoNeverChangesTheAroma(int taps) { Assert.AreEqual(1.0, Play(0, taps).Aroma, 1e-9); Assert.AreEqual(0.4, Play(5, taps).Aroma, 1e-9); }
        [Test] public void AromaStaysAtTheBaseDuringTheDemo() { var s = new RhythmSession(V5()); s.BeginRound(); s.Press(1); s.Press(2); Assert.AreEqual(0.4, s.Aroma, 1e-9); }
        [TestCase(0.25, 1.0)] [TestCase(-0.25, 1.0)] [TestCase(0.26, 0.4)] [TestCase(-0.26, 0.4)] public void AQuarterSecondIsStillInTime(double late, double aroma) => Assert.AreEqual(aroma, Play(late, 2).Aroma, 1e-9);
        [Test] public void TheDemoDoesNotCountTowardsTheEasyPhrase()
        {
            var s = new RhythmSession(V5()); s.BeginRound(); s.EndRound(); s.BeginRound(); s.EndRound(); s.BeginRound(); Assert.AreEqual(new[] { 0, 1, 2 }, s.Beats, "only one timed round missed so far"); s.EndRound(); s.BeginRound(); Assert.AreEqual(new[] { 0, 2 }, s.Beats, "two timed rounds missed");
        }
        [Test] public void TheClockStartsAfterTheDemo()
        {
            var s = new RhythmSession(V5()); for (int r = 1; r < 5; r++) { Assert.AreEqual(3 + 6 * (r - 1), s.RoundStart(r), 1e-9); Assert.AreEqual(6 + 6 * (r - 1), s.ResponseStart(r), 1e-9); } Assert.AreEqual(27, s.TotalSec, 1e-9);
        }

        static (List<double> retaps, double gaveUp) Wait(DemoWait w, double sec) { var at = new List<double>(); double up = -1; for (int i = 1; i <= sec * 10; i++) { var c = w.Tick(0.1); if (c == DemoCall.Retap) at.Add(System.Math.Round(i * 0.1, 1)); if (c == DemoCall.GiveUp && up < 0) up = System.Math.Round(i * 0.1, 1); } return (at, up); }
        [Test] public void WhileWaitingHeTapsAgainAtTwentyThenMovesOnAtSixty() { var (retaps, up) = Wait(new DemoWait(V5()), 70); Assert.AreEqual(new[] { 20.0 }, retaps.ToArray()); Assert.AreEqual(60, up, 0.11); }
        [Test] public void ATapStartsTheWaitOver() { var w = new DemoWait(V5()); Wait(w, 19); w.Tap(); var (retaps, up) = Wait(w, 61); Assert.AreEqual(new[] { 20.0 }, retaps.ToArray()); Assert.AreEqual(60, up, 0.11); }
        [Test] public void TheDemoCanNeverHangForever() { var c = V5(); c.demoGiveUpSec = 0; Assert.Greater(Wait(new DemoWait(c), 120).gaveUp, 0, "a missing number still moves on"); }

        // 縮圈：1＝剛出現（兩倍大），0＝貼上的那一刻，-1＝沒有在縮
        [TestCase(-0.76, -1)] [TestCase(-0.75, 1)] [TestCase(-0.375, 0.5)] [TestCase(0, 0)] [TestCase(0.01, -1)] public void TheOuterRingClosesDuringTheBeatBefore(double t, double want) => Assert.AreEqual(want, RhythmCue.Approach(t, 0, 0.75), 1e-6);
        [Test] public void OnlyOneRingClosesAtATime()
        {
            var c = V5(); foreach (var r in c.rounds) for (double t = -0.75; t < 3; t += 0.01) Assert.LessOrEqual(r.beats.Count(b => RhythmCue.Approach(t, b * 0.75, 0.75) > 0), 1, "t " + t);
        }
        [TestCase(1.0, 1)] [TestCase(0.7, 1)] [TestCase(0.5, 2)] [TestCase(0.3, 3)] [TestCase(0.0, 3)] [TestCase(-1.0, 0)] public void WithoutMotionTheEdgeThickensInThreeSteps(double approach, int steps) => Assert.AreEqual(steps, RhythmCue.EdgeSteps(approach));
        [Test] public void ThePotLightsOneBeatBeforeThePlayersPhraseAndOnlyThen()
        {
            foreach (var (t, on) in new[] { (0.0, false), (2.24, false), (2.25, true), (3.0, true), (5.99, true), (6.0, false) }) Assert.AreEqual(on, RhythmCue.PlayersTurn(t, 3, 0.75), "t " + t);
        }

        [Test] public void ARoundHasAPulseOnEveryBeatAndOneTurnCue()
        {
            var got = RhythmScore.Round(V5(), new[] { 0, 2, 3 }, 10).ToArray(); double[] At(string n) => got.Where(x => x.sound == n).Select(x => x.at).ToArray();
            Assert.AreEqual(new[] { 10, 10.75, 11.5, 12.25, 13, 13.75, 14.5, 15.25 }, At("beat_pulse")); Assert.AreEqual(new[] { 10, 11.5, 12.25 }, At("pot_tap_stranger")); Assert.AreEqual(new[] { 12.25 }, At("turn_cue")); Assert.AreEqual(12, got.Length);
        }
        [Test] public void TheDemoHasNoPulses() { var got = RhythmScore.Demo(V5(), new[] { 0, 2 }, 5).ToArray(); Assert.AreEqual(new[] { "pot_tap_stranger", "pot_tap_stranger", "turn_cue" }, got.Select(x => x.sound).ToArray()); Assert.AreEqual(new[] { 5, 6.5, 7.25 }, got.Select(x => x.at).ToArray()); }
        [Test] public void TheLeadInIsFourSoftTapsWithoutPulses() { var got = RhythmScore.LeadIn(V5(), 10).ToArray(); Assert.AreEqual(new[] { 7, 7.75, 8.5, 9.25 }, got.Select(x => x.at).ToArray()); Assert.IsTrue(got.All(x => x.sound == "beat_lead")); }
        [Test] public void TheScoreHandsOutEachSoundOnceShortlyBefore()
        {
            var q = new CueQueue(); q.Add(RhythmScore.LeadIn(V5(), 3)); Assert.AreEqual(new[] { 0.0 }, q.Due(0, 0.2).Select(x => x.at).ToArray()); Assert.IsEmpty(q.Due(0.1, 0.2)); Assert.AreEqual(new[] { 0.75 }, q.Due(0.6, 0.2).Select(x => x.at).ToArray()); Assert.AreEqual(2, q.Due(9, 0).Count()); Assert.IsEmpty(q.Due(99, 0));
            q.Add(RhythmScore.LeadIn(V5(), 200)); q.Clear(); Assert.IsEmpty(q.Due(999, 0));
        }
    }
}
