using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Slice
{
    public class FlowTests
    {
        static SliceFlow At(Beat b) { var f = new SliceFlow(); if (b > Beat.Arrive) f.Sit(false); while (f.Current < b) f.Complete(); return f; }

        [Test] public void PlaysThroughAllSixBeats()
        {
            var f = new SliceFlow(); var seen = new List<Beat> { f.Current }; f.Sit(false); seen.Add(f.Current);
            while (f.Current != Beat.Ended) { f.Complete(); seen.Add(f.Current); }
            Assert.AreEqual(new[] { Beat.Arrive, Beat.Firewood, Beat.Ask, Beat.Cook, Beat.Cards, Beat.Farewell, Beat.Ended }, seen); Assert.IsFalse(f.PlayerLeft); Assert.IsEmpty(f.Skipped);
        }
        [TestCase(Beat.Firewood, Beat.Ask)] [TestCase(Beat.Ask, Beat.Cook)] [TestCase(Beat.Cook, Beat.Cards)] [TestCase(Beat.Cards, Beat.Farewell)]
        public void SkipGoesToTheNextBeat(Beat from, Beat to) { var f = At(from); Assert.IsTrue(f.CanSkip); f.Skip(); Assert.AreEqual(to, f.Current); Assert.AreEqual(new[] { from }, f.Skipped.ToArray()); }
        [TestCase(Beat.Arrive)] [TestCase(Beat.Farewell)] public void FirstAndLastBeatsCannotBeSkipped(Beat b) { var f = At(b); Assert.IsFalse(f.CanSkip); f.Skip(); Assert.AreEqual(b, f.Current); }
        [Test] public void LeavingFromAnyBeatGoesToFarewell()
        {
            for (var b = Beat.Arrive; b <= Beat.Farewell; b++) { var f = At(b); f.Leave(); Assert.AreEqual(Beat.Farewell, f.Current, b.ToString()); Assert.IsTrue(f.PlayerLeft); Assert.AreEqual(b, f.LeftDuring); f.Complete(); Assert.AreEqual(Beat.Ended, f.Current); }
        }
        [Test] public void LeavingTwiceKeepsTheFirst() { var f = At(Beat.Cards); f.Leave(); f.Leave(); Assert.AreEqual(Beat.Cards, f.LeftDuring); }
        [Test] public void SittingFarStillReachesFarewell()
        {
            var f = new SliceFlow(); f.Sit(true); Assert.IsTrue(f.Far); while (f.Current < Beat.Farewell) f.Skip();
            Assert.AreEqual(new[] { Beat.Firewood, Beat.Ask, Beat.Cook, Beat.Cards }, f.Skipped.ToArray()); Assert.IsFalse(f.PlayerLeft);
        }
        [Test] public void AFarPlayerCanJoinLater() { var f = new SliceFlow(); f.Sit(true); f.Skip(); f.Join(); Assert.IsFalse(f.Far); Assert.AreEqual(Beat.Ask, f.Current); }

        static readonly HintsConfig Hints = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText("Assets/_Slice/Config/slice_flow.json"))["hints"].ToObject<HintsConfig>();
        static HintLevel[] Run(HintTimer t, float sec, bool waiting = true) { var got = new List<HintLevel>(); for (float x = 0; x < sec; x += 0.1f) { var h = t.Tick(0.1f, waiting); if (h != HintLevel.None) got.Add(h); } return got.ToArray(); }
        [TestCase(2)] [TestCase(3)] [TestCase(5)] public void HintsOpenAtOnceThenComeInThreeStepsThenStayQuiet(int beat) => Assert.AreEqual(new[] { HintLevel.Open, HintLevel.Gentle, HintLevel.Point, HintLevel.Icon }, Run(new HintTimer(Hints, beat), 180));
        [Test] public void HintsComeAtTwoTenTwentyAndThirtySeconds()
        {
            var t = new HintTimer(Hints, 2); var at = new List<int>(); for (int i = 1; i <= 1800; i++) if (t.Tick(0.1f, true) != HintLevel.None) at.Add((int)System.Math.Round(i * 0.1)); Assert.AreEqual(new[] { 2, 10, 20, 30 }, at.ToArray());
        }
        [Test] public void TheFirstBeatGetsNoOpeningAndNoPointing() => Assert.AreEqual(new[] { HintLevel.Gentle, HintLevel.Icon }, Run(new HintTimer(Hints, 1), 180));
        [Test] public void AnyActionRestartsTheClockButPointingAndIconStayOncePerWait()
        {
            var t = new HintTimer(Hints, 2); Run(t, 35); t.Touch(); Assert.AreEqual(0, t.Idle); Assert.AreEqual(new[] { HintLevel.Open, HintLevel.Gentle }, Run(t, 180));
            t.NewWait(); Assert.AreEqual(new[] { HintLevel.Open, HintLevel.Gentle, HintLevel.Point, HintLevel.Icon }, Run(t, 180), "the next step gets its own hints");
        }
        [Test] public void DrawingACardKeepsTheOldSlowerHints()
        {
            var t = new HintTimer(Spec.B.hints, 5); var at = new List<int>(); for (int i = 1; i <= 1800; i++) if (t.Tick(0.1f, true) != HintLevel.None) at.Add((int)System.Math.Round(i * 0.1)); Assert.AreEqual(new[] { 10, 25, 45 }, at.ToArray());
        }
        [Test] public void HintsDoNotCountWhileOthersAct() => Assert.IsEmpty(Run(new HintTimer(Hints, 5), 60, false));
        [Test] public void InputResetsTheClockAndTheIconShowsOnlyOnce()
        {
            var t = new HintTimer(Hints, 3); Run(t, 9); t.ValidInput(); Assert.AreEqual(new[] { HintLevel.Open }, Run(t, 9)); Run(t, 60); t.ValidInput();
            Assert.AreEqual(new[] { HintLevel.Open, HintLevel.Gentle, HintLevel.Point }, Run(t, 60)); Assert.AreEqual(2, t.LongPauses(10));
        }

        static readonly FireConfig F = JsonConvert.DeserializeObject<FireConfig>(File.ReadAllText("Assets/_Slice/Config/fire_sound.json"));
        [Test] public void FirePowerStaysInRangeAndBreathes()
        {
            var p = new FirePower(F, 7); double lo = 9, hi = 0, last = p.Value; for (int i = 0; i < 6000; i++) { p.Tick(0.05); lo = System.Math.Min(lo, p.Value); hi = System.Math.Max(hi, p.Value); Assert.Less(System.Math.Abs(p.Value - last), 0.03, "smooth"); last = p.Value; }
            Assert.That(lo, Is.InRange(0.80, 0.95)); Assert.That(hi, Is.InRange(1.05, 1.20));
        }
        [Test] public void ALogRaisesTheFireThenFades()
        {
            Assert.AreEqual(1, FirePower.LogFactor(F.firePower.log, -0.1), 1e-9);
            double top = Enumerable.Range(0, 400).Max(i => FirePower.LogFactor(F.firePower.log, i * 0.01)); Assert.AreEqual(1.31, top, 0.01); Assert.AreEqual(1.05, FirePower.LogFactor(F.firePower.log, 13), 0.01);
            var p = new FirePower(F, 7); var q = new FirePower(F, 7); p.AddLog(); p.AddLog(); for (int i = 0; i < 30; i++) { p.Tick(0.05); q.Tick(0.05); }
            Assert.That(p.Value / q.Value, Is.InRange(1.25, 1.32), "two logs at once do not stack");
        }

        [Test] public void TurnScriptsMatchTheTimingTable()
        {
            foreach (var t in Spec.B.card.timing)
            {
                var steps = TurnScript.BeforePlace(t); steps.Add(TurnScript.Place(t, ShowEvent.Draw(t.actor, Actor.Player, false, -1)));
                Assert.AreEqual(new[] { "turnShift", "think", "reach", "hold", "pull", "quiet", "place" }, steps.Select(s => s.Name).ToArray());
                Assert.AreEqual(t.total, steps.Sum(s => s.Duration), 1e-5); float at = 0; foreach (var s in steps) { Assert.AreEqual(at, s.Start, 1e-5); at += s.Duration; }
            }
        }
        [Test] public void OnlyAMatchChangesThePlaceStep()
        {
            var t = Spec.B.card.timing[0]; Assert.AreEqual("card_tuck", TurnScript.Place(t, ShowEvent.Draw(Actor.Stranger, Actor.Grandpa, false, -1)).Sound); Assert.AreEqual("card_pair", TurnScript.Place(t, ShowEvent.Draw(Actor.Stranger, Actor.Grandpa, true, 4)).Sound);
        }
    }
}
