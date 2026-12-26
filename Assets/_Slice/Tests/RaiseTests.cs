using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace Slice
{
    // 第五版抬牌（平衡「切片第五版數字」§1、§3；UIUX §10-4）
    public class RaiseTests
    {
        static readonly CardConfig C = Spec.B.card;
        static CardGame Table(List<int> stranger, List<int> grandpa, List<int> player, int seed) => CardGame.FromHands(C, new[] { stranger, grandpa, player }, new Random(seed));
        // 輪到爺爺抽玩家：先讓陌生人抽一張
        static CardGame GrandpasTurn(List<int> player, int seed) { var g = Table(new List<int> { 13 }, new List<int> { 15, 17 }, player, seed); g.BeginTurn(out _, out _); g.Draw(0); g.Place(); g.BeginTurn(out var d, out var t); Assert.AreEqual((Actor.Grandpa, Actor.Player), (d, t)); return g; }

        [Test] public void WhereTheGhostIsNeverChangesWhatGrandpaTakes()
        {
            for (int seed = 0; seed < 400; seed++) for (int raised = -1; raised < 5; raised++)
            {
                var picks = new HashSet<int>(); for (int ghost = 0; ghost < 5; ghost++) { var hand = new List<int> { 1, 3, 5, 7 }; hand.Insert(ghost, CardGame.Ghost); picks.Add(GrandpasTurn(hand, seed).BotPick(raised)); }
                Assert.AreEqual(1, picks.Count, $"seed {seed} raised {raised}");
            }
        }
        [TestCase(6, 0.292)] [TestCase(4, 0.363)] [TestCase(2, 0.575)] public void HowOftenTheRaisedCardIsTaken(int cards, double want)
        {
            var hand = Enumerable.Range(0, cards).Select(i => 2 * i + 1).ToList(); int got = 0, n = 10000; for (int k = 0; k < n; k++) if (GrandpasTurn(hand, k).BotPick(1) == 1) got++; Assert.AreEqual(want, got / (double)n, 0.02);
        }
        [Test] public void AboutFifteenPercentAreTakenJustBecauseTheCardIsRaised()
        {
            var rng = new Random(5); int n = 10000, fooled = 0; for (int k = 0; k < n; k++) if (BlindPick.Choose(rng, 1000000, 7, C.bait.chance) == 7) fooled++; Assert.AreEqual(0.15, fooled / (double)n, 0.015);      // 牌多到不可能剛好抽中，只剩上當的
        }
        [Test] public void WithoutARaisedCardEveryCardIsEquallyLikely() { var n = new int[5]; var hand = new List<int> { 1, 3, 5, 7, 9 }; for (int k = 0; k < 10000; k++) n[GrandpasTurn(hand, k).BotPick(-1)]++; foreach (int x in n) Assert.AreEqual(0.2, x / 10000.0, 0.02); }
        [Test] public void TheStrangerIsNeverFooled()
        {
            var hand = new List<int> { 1, 3, 5, 7 }; for (int k = 0; k < 500; k++) { var a = Table(new List<int> { 13 }, new List<int>(), hand, k); a.BeginTurn(out var d, out var t); Assert.AreEqual((Actor.Stranger, Actor.Player), (d, t)); var b = Table(new List<int> { 13 }, new List<int>(), hand, k); b.BeginTurn(out _, out _); Assert.AreEqual(b.BotPick(-1), a.BotPick(2)); }
        }
        [Test] public void RaisingUsesUpTheSameLuck() { for (int s = 0; s < 200; s++) { var a = new Random(s); var b = new Random(s); BlindPick.Choose(a, 5, 2, 0.15); BlindPick.Choose(b, 5, -1, 0.15); Assert.AreEqual(a.Next(), b.Next()); } }
        [Test] public void ARaisedSpotThatIsNotThereIsIgnored() { var rng = new Random(1); for (int k = 0; k < 2000; k++) Assert.That(BlindPick.Choose(rng, 3, 9, 1), Is.InRange(0, 2)); }

        static double[] LoseRates(Func<IReadOnlyList<int>, int> raise, int seed)
        {
            var rng = new Random(seed); int n = 40000; var lose = new int[3];
            for (int k = 0; k < n; k++) { var g = CardGame.Deal(C, rng); while (g.BeginTurn(out _, out var t)) { g.Draw(g.BotPick(t == Actor.Player ? raise(g.HandOf(Actor.Player)) : -1)); g.Place(); } lose[(int)g.Loser.Value]++; }
            return lose.Select(x => x / (double)n).ToArray();
        }
        [Test] public void NobodyRaisingKeepsTheGameEven() { var r = LoseRates(h => -1, 11); TestContext.WriteLine(string.Join(" ", r.Select(x => x.ToString("P1")))); foreach (var x in r) Assert.That(x, Is.InRange(Spec.B.check.loseRateMin, Spec.B.check.loseRateMax)); }
        [Test] public void AlwaysRaisingTheGhostHelpsALittle() { var r = LoseRates(h => h.ToList().IndexOf(CardGame.Ghost), 12); TestContext.WriteLine(string.Join(" ", r.Select(x => x.ToString("P1")))); Assert.That(r[(int)Actor.Player], Is.InRange(Spec.B.check.baitLoseRateMin, Spec.B.check.baitLoseRateMax)); }

        // ---- 手上的操作 ----
        static HandTap Tap(HandRaise h, int i, int n = 5) { h.Step(i, n, true, false); return h.Step(i, n, false, true); }
        [Test] public void OneTapRaisesAnotherTapLowers() { var h = new HandRaise(); Assert.AreEqual(HandTap.Raised, Tap(h, 2)); Assert.AreEqual(2, h.Raised); Assert.AreEqual(HandTap.Lowered, Tap(h, 2)); Assert.AreEqual(-1, h.Raised); }
        [Test] public void OnlyOneCardIsUpAndChangesAreCounted() { var h = new HandRaise(); Tap(h, 1); Tap(h, 3); Assert.AreEqual(3, h.Raised); Assert.AreEqual(1, h.Swaps); Tap(h, 3); Tap(h, 0); Assert.AreEqual(2, h.Swaps); Assert.AreEqual(0, h.Raised); }
        [Test] public void SlidingOffChangesNothing() { var h = new HandRaise(); Tap(h, 1); h.Step(3, 5, true, false); h.Step(-1, 5, false, false); Assert.AreEqual(HandTap.None, h.Step(-1, 5, false, true)); Assert.AreEqual(1, h.Raised); }
        [Test] public void AFingerThatStartedOutsideDoesNotCount() { var h = new HandRaise(); h.Step(-1, 5, true, false); h.Step(2, 5, false, false); Assert.AreEqual(HandTap.None, h.Step(2, 5, false, true)); Assert.AreEqual(-1, h.Raised); }
        [Test] public void AfterTheLockNothingChanges() { var h = new HandRaise(); Tap(h, 1); h.Lock(); Assert.AreEqual(HandTap.Refused, Tap(h, 3)); Assert.AreEqual(HandTap.Refused, Tap(h, 1)); Assert.AreEqual(1, h.Raised); }
        [Test] public void AHeldFingerIsDroppedByTheLock() { var h = new HandRaise(); h.Step(2, 5, true, false); Assert.IsTrue(h.Holding); h.Lock(); Assert.IsFalse(h.Holding); Assert.AreEqual(HandTap.None, h.Step(2, 5, false, true)); Assert.AreEqual(-1, h.Raised); }
        [Test] public void OnceDrawnEverythingIsDownAgain() { var h = new HandRaise(); Tap(h, 1); Tap(h, 2); h.Lock(); h.Reset(); Assert.AreEqual((-1, 0, false), (h.Raised, h.Swaps, h.Locked)); Assert.AreEqual(HandTap.Raised, Tap(h, 4)); }
        [Test] public void ArrowsStartInTheMiddleAndSpaceToggles()
        {
            var h = new HandRaise(); Assert.AreEqual(HandTap.None, h.Toggle(5), "nothing chosen yet"); h.Move(1, 5); Assert.AreEqual(2, h.Cursor); h.Move(1, 5); h.Move(1, 5); h.Move(1, 5); Assert.AreEqual(4, h.Cursor); Assert.AreEqual(HandTap.Raised, h.Toggle(5)); Assert.AreEqual(4, h.Raised); h.Move(-1, 5); Assert.AreEqual(HandTap.Raised, h.Toggle(5)); Assert.AreEqual(3, h.Raised); Assert.AreEqual(HandTap.Lowered, h.Toggle(5));
        }

        // ---- 弧線 ----
        [Test] public void TheArcRunsFromSmallToLargeTowardsWhoDraws()
        {
            var d = DrawArc.Dots(new Vector2(10, 40), new Vector2(70, 30), 8, 3, 0.8f, 2, 0); Assert.Greater(d.Count, 15); for (int i = 1; i < d.Count; i++) { Assert.Greater(d[i].Size, d[i - 1].Size); float gap = (d[i].At - d[i - 1].At).magnitude; Assert.That(gap, Is.InRange(2.4f, 3.9f)); } Assert.Less((d[0].At - new Vector2(10, 40)).magnitude, 3); Assert.Less((d[d.Count - 1].At - new Vector2(70, 30)).magnitude, 3.5f); Assert.That(d[0].Size, Is.EqualTo(0.8f).Within(0.1f)); Assert.That(d[d.Count - 1].Size, Is.EqualTo(2f).Within(0.12f));
            Assert.That(d.Max(x => x.At.y - Mathf.Lerp(40, 30, (x.At.x - 10) / 60)), Is.EqualTo(8f).Within(0.3f), "arches up 8H");
        }
        [Test] public void TheArcStartsAtTheSideOfTheCardsFacingWhoDraws() { var b = new Rect(10, 20, 20, 10); Assert.AreEqual(new Vector2(30, 25), DrawArc.Leave(b, new Vector2(100, 25))); Assert.AreEqual(new Vector2(20, 20), DrawArc.Leave(b, new Vector2(20, -50))); var p = DrawArc.Leave(b, new Vector2(60, 65)); Assert.AreEqual(30, p.y, 1e-3f); Assert.AreEqual(25, p.x, 1e-3f); }
        [Test] public void DotsMoveTowardsWhoDraws() { var a = DrawArc.Dots(Vector2.zero, new Vector2(60, 0), 8, 3, 0.8f, 2, 0); var b = DrawArc.Dots(Vector2.zero, new Vector2(60, 0), 8, 3, 0.8f, 2, 0.4f); Assert.Greater(a.Count, 10); for (int i = 0; i < a.Count - 1; i++) Assert.Greater(b[i].At.x, a[i].At.x); }
    }
}
