using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Slice
{
    public class RhythmTests
    {
        static readonly RhythmConfig R = Spec.B.rhythm;
        static IEnumerable<string> Names => Spec.Names("rhythmCases");

        [TestCaseSource(nameof(Names))] public void RhythmCase(string name)
        {
            var c = Spec.Case("rhythmCases", name); var s = new RhythmSession(R); double shown = 0;
            for (int r = 0; r < R.rounds.Length; r++)
            {
                s.BeginRound(); Assert.AreEqual(r, s.Round);
                foreach (var t in c["presses"][r]["times"].Select(x => (double)x).OrderBy(x => x)) { s.Press(t); Assert.GreaterOrEqual(s.Aroma, shown - 1e-9, "aroma never drops"); shown = s.Aroma; }
                var want = c["expected"]["rounds"][r];
                Assert.AreEqual(want["beats"].Select(x => (int)x).ToArray(), s.Beats, "beats of round " + (r + 1)); Assert.AreEqual((int)want["hits"], s.Hits, "hits of round " + (r + 1)); s.EndRound();
            }
            Assert.AreEqual((double)c["expected"]["aroma"], s.Aroma, 0.0001);
        }

        [Test] public void Timeline()
        {
            var s = new RhythmSession(R); Assert.AreEqual(0.75, s.BeatSec, 1e-9);
            int d = R.demoRounds; for (int r = d; r < 5; r++) { Assert.AreEqual(3 + 6 * (r - d), s.RoundStart(r), 1e-9); Assert.AreEqual(6 + 6 * (r - d), s.ResponseStart(r), 1e-9); }
            Assert.AreEqual(3 + 6 * (5 - d), s.TotalSec, 1e-9);
        }

        [Test] public void RestartingARoundForgetsOnlyThatRound()
        {
            var s = new RhythmSession(R); s.BeginRound(); s.Press(0); s.Press(1.5); s.EndRound(); s.BeginRound(); s.Press(0); s.RestartRound();
            Assert.AreEqual(1, s.Round); Assert.AreEqual(0, s.Hits); Assert.IsTrue(s.Press(0).Hit);
        }

        [Test] public void OffsetIsNegativeWhenEarly() { var s = new RhythmSession(R); for (int d = 0; d < R.demoRounds; d++) { s.BeginRound(); s.EndRound(); } s.BeginRound(); var p = s.Press(1.4); Assert.IsTrue(p.Hit); Assert.AreEqual(2, p.Beat); Assert.AreEqual(-0.1, p.OffsetSec, 1e-6); }
    }
}
