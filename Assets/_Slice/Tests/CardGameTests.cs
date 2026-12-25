using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Slice
{
    static class Spec
    {
        public static readonly Balance B = Balance.Parse(File.ReadAllText("Assets/_Slice/Config/slice_balance.json"));
        public static readonly JObject Cases = JObject.Parse(File.ReadAllText("Assets/_Slice/Tests/test_cases.json"));
        public static IEnumerable<string> Names(string group) => Cases[group].Select(c => (string)c["name"]);
        public static JToken Case(string group, string name) => Cases[group].First(c => (string)c["name"] == name);
        public static Actor A(JToken t) => (Actor)Enum.Parse(typeof(Actor), (string)t, true);
    }

    public class CardGameTests
    {
        static readonly CardConfig C = Spec.B.card;
        static List<int>[] Hands(JToken t) { var h = new List<int>[3]; foreach (var x in t) h[(int)Spec.A(x["actor"])] = x["cards"].Select(c => (int)c).ToList(); return h; }

        [Test] public void ConfigCopiesMatchTheSpecFiles()
        {
            Assert.AreEqual(File.ReadAllText("_規格/平衡規格/slice_balance.json"), File.ReadAllText("Assets/_Slice/Config/slice_balance.json"));
            Assert.AreEqual(File.ReadAllText("_規格/平衡規格/test_cases.json"), File.ReadAllText("Assets/_Slice/Tests/test_cases.json"));
        }

        [TestCase(0)] [TestCase(1)] public void DealCase(int i)
        {
            var c = Spec.Cases["dealCases"][i]; var hands = CardGame.DealDeck(C, c["deck"].Select(x => (int)x).ToList());
            Assert.AreEqual(new[] { 7, 6, 6 }, hands.Select(h => h.Count).ToArray());
            var left = hands.Select(h => CardGame.StripPairs(h)).ToArray(); var want = Hands(c["afterPairs"]);
            for (int a = 0; a < 3; a++) Assert.AreEqual(want[a], left[a], ((Actor)a).ToString());
            Assert.AreEqual((bool)c["needRedeal"], CardGame.NeedRedeal(C, left));
        }

        static IEnumerable<string> CardCaseNames => Spec.Names("cardCases");
        [TestCaseSource(nameof(CardCaseNames))] public void CardCase(string name)
        {
            var c = Spec.Case("cardCases", name); var g = CardGame.FromHands(C, Hands(c["hands"]), new Random(1)); var show = new List<ShowEvent>();
            int leave = (int)c["leaveAfterDraws"], i = 0;
            while (true)
            {
                if (leave >= 0 && i == leave) { show.Add(g.Leave()); break; }
                if (!g.BeginTurn(out var drawer, out var target)) { show.Add(g.End()); break; }
                int card = (int)c["drawCards"][i++]; int at = g.HandOf(target).ToList().IndexOf(card); Assert.GreaterOrEqual(at, 0, "target does not hold " + card);
                g.Draw(at); show.Add(g.Place());
            }
            var want = c["expectedDraws"].ToList(); Assert.AreEqual(want.Count, g.Records.Count);
            for (int k = 0; k < want.Count; k++)
            {
                var r = g.Records[k];
                Assert.AreEqual((Spec.A(want[k]["drawer"]), Spec.A(want[k]["target"]), (int)want[k]["card"], (bool)want[k]["matched"]), (r.Drawer, r.Target, r.Card, r.Matched), "draw " + k);
                Assert.AreEqual((r.Drawer, r.Target, r.Matched, r.Matched ? CardGame.Kind(r.Card) : -1), (show[k].Drawer, show[k].Target, show[k].Matched, show[k].PairKind), "show " + k);
            }
            string loser = (string)c["expectedLoser"]; var last = show[show.Count - 1];
            if (loser == "") { Assert.AreEqual(ShowType.Dissolved, last.Type); Assert.IsNull(g.Loser); }
            else { Assert.AreEqual(ShowType.End, last.Type); Assert.AreEqual(Spec.A(loser), last.Loser); Assert.AreEqual(Spec.A(loser), g.Loser); }
        }

        [Test] public void MatchIsNotKnownBeforePlace()
        {
            var g = CardGame.FromHands(C, new[] { new List<int> { 1, 3 }, new List<int> { 2, 5 }, new List<int> { 0, 4, 6 } }, new Random(1));
            g.BeginTurn(out _, out _); g.Draw(0);
            Assert.AreEqual(0, g.Records.Count); g.Place(); Assert.AreEqual(1, g.Records.Count);
        }

        [Test] public void LeavingWithACardInTheAirDissolvesWithoutALoser()
        {
            var g = CardGame.FromHands(C, new[] { new List<int> { 1, 3 }, new List<int> { 2, 5 }, new List<int> { 0, 4, 6 } }, new Random(1));
            g.BeginTurn(out _, out _); g.Draw(0);
            Assert.AreEqual(ShowType.Dissolved, g.Leave().Type); Assert.IsNull(g.Loser); Assert.IsTrue(g.Over); Assert.IsFalse(g.BeginTurn(out _, out _));
        }

        [Test] public void BotHandIsReshuffledAfterReceiving()
        {
            var positions = new HashSet<int>();
            for (int seed = 0; seed < 40; seed++)
            {
                var g = CardGame.FromHands(C, new[] { new List<int> { 1, 3, 5, 7 }, new List<int> { 0 }, new List<int> { 2 } }, new Random(seed));
                g.BeginTurn(out _, out _); g.Draw(0); g.Place(); positions.Add(g.HandOf(Actor.Stranger).ToList().IndexOf(0));
            }
            Assert.Greater(positions.Count, 3, "the drawn card must not stay in a trackable spot");
        }

        [Test] public void PlayerHandKeepsItsOrder()
        {
            var g = CardGame.FromHands(C, new[] { new List<int> { 5, 9 }, new List<int>(), new List<int> { 1, 3, 7 } }, new Random(3));
            Assert.IsTrue(g.BeginTurn(out var d, out _)); Assert.AreEqual(Actor.Stranger, d); g.Draw(0); g.Place();           // 抽走 1
            Assert.IsTrue(g.BeginTurn(out d, out var t)); Assert.AreEqual((Actor.Player, Actor.Stranger), (d, t));
            g.Draw(g.HandOf(Actor.Stranger).ToList().IndexOf(9)); g.Place();
            Assert.AreEqual(new[] { 3, 7, 9 }, g.HandOf(Actor.Player).ToArray());
        }

        // 1 萬局：都會結束、輸率、抽到鬼與一般沒成對的演出紀錄相同
        [Test] public void TenThousandGames()
        {
            var rng = new Random(20261225); int n = Spec.B.check.autoGames; var lose = new int[3]; var draws = new List<int>(); long redeals = 0; int still = 0;
            var ghostLogs = new HashSet<string>(); var plainLogs = new HashSet<string>();
            for (int k = 0; k < n; k++)
            {
                var g = CardGame.Deal(C, rng); redeals += g.Redeals; Assert.GreaterOrEqual(new[] { Actor.Stranger, Actor.Grandpa, Actor.Player }.Min(a => g.HandOf(a).Count), C.minHandAfterInitialPairs);
                while (g.BeginTurn(out var d, out var t))
                {
                    var timing = d == Actor.Player ? C.playerTiming : C.timing.First(x => x.actor == d); int pick = g.BotPick(); Assert.That(pick, Is.InRange(0, g.HandOf(t).Count - 1));
                    var log = TurnScript.BeforePlace(timing); g.Draw(pick); var e = g.Place(); log.Add(TurnScript.Place(timing, e));
                    if (e.Matched) continue;
                    var text = d + ":" + e.PairKind + ":" + string.Join("|", log.Select(s => s.Name + "," + s.Action + "," + s.Sound + "," + s.Start + "," + s.Duration));
                    (g.Records[g.Records.Count - 1].Card == CardGame.Ghost ? ghostLogs : plainLogs).Add(text);
                    Assert.Less(g.Records.Count, Spec.B.check.watchdogDraws, "too many draws");
                }
                Assert.IsTrue(g.Over); var l = g.End().Loser; Assert.AreEqual(new[] { CardGame.Ghost }, g.HandOf(l).ToArray()); lose[(int)l]++; draws.Add(g.Records.Count);
                if (g.Records.All(r => r.Card != CardGame.Ghost)) still++;
            }
            draws.Sort(); var rate = lose.Select(x => x / (double)n).ToArray();
            TestContext.WriteLine($"games={n} lose stranger={rate[0]:P1} grandpa={rate[1]:P1} player={rate[2]:P1} draws median={draws[n / 2]} p10={draws[n / 10]} p90={draws[n * 9 / 10]} max={draws[n - 1]} redeals/game={redeals / (double)n:0.00} ghostNeverMoved={still / (double)n:P1}");
            foreach (var r in rate) Assert.That(r, Is.InRange(Spec.B.check.loseRateMin, Spec.B.check.loseRateMax));
            CollectionAssert.AreEquivalent(plainLogs, ghostLogs); Assert.AreEqual(3, ghostLogs.Count, "one identical script per drawer");
        }

        [Test] public void ShowAssemblyCannotSeeTheRules()
        {
            var show = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Slice.Show");
            CollectionAssert.DoesNotContain(show.GetReferencedAssemblies().Select(a => a.Name).ToArray(), "Slice.Rules");
            StringAssert.DoesNotContain("Slice.Rules", File.ReadAllText("Assets/_Slice/Scripts/Show/Slice.Show.asmdef"));
        }
    }
}
