using System;
using System.Collections.Generic;
using System.Linq;

namespace Slice
{
    // 規則紀錄：有牌的身分，含鬼。只能給規則紀錄檔和玩家自己的手牌介面，不能交給演出程式。
    public readonly struct RuleRecord
    {
        public readonly Actor Drawer, Target; public readonly int Card; public readonly bool Matched;
        public RuleRecord(Actor drawer, Actor target, int card, bool matched) { Drawer = drawer; Target = target; Card = card; Matched = matched; }
    }

    // 三人抽鬼牌。0＝鬼；1..18 中 (id-1)/2 相同為一對。
    public sealed class CardGame
    {
        public const int Ghost = 0;
        static readonly int Actors = Enum.GetValues(typeof(Actor)).Length;

        readonly CardConfig cfg; readonly Random rng; readonly List<int>[] hands; readonly List<int>[] initialPairs;
        readonly List<RuleRecord> records = new List<RuleRecord>();
        int turn; Actor drawer, target; int? inAir; bool left;

        CardGame(CardConfig cfg, List<int>[] hands, List<int>[] initialPairs, Random rng, int redeals)
        {
            this.cfg = cfg; this.rng = rng; this.hands = hands; this.initialPairs = initialPairs; Redeals = redeals;
            turn = Array.IndexOf(cfg.turnOrder, cfg.firstDrawer);
        }

        public static int Kind(int card) => card == Ghost ? -1 : (card - 1) / 2;

        public static List<int>[] DealDeck(CardConfig cfg, IReadOnlyList<int> deck)
        {
            var h = Empty();
            for (int i = 0; i < deck.Count; i++) h[(int)cfg.dealOrder[i % cfg.dealOrder.Length]].Add(deck[i]);
            return h;
        }
        public static List<int> StripPairs(IReadOnlyList<int> hand) => hand.Where(c => hand.Count(x => Kind(x) == Kind(c)) == 1).ToList();
        public static bool NeedRedeal(CardConfig cfg, List<int>[] hands) => hands.Min(h => h.Count) < cfg.minHandAfterInitialPairs;

        public static CardGame Deal(CardConfig cfg, Random rng)
        {
            var deck = Enumerable.Range(0, cfg.pairCount * 2 + cfg.ghostCount).ToList();
            for (int k = 0; k < cfg.maxRedeals; k++)
            {
                Shuffle(deck, rng); var dealt = DealDeck(cfg, deck); var kept = dealt.Select(h => StripPairs(h)).ToArray();
                if (NeedRedeal(cfg, kept)) continue;
                var pairs = dealt.Select((h, a) => h.Except(kept[a]).Select(Kind).Distinct().ToList()).ToArray();
                return new CardGame(cfg, kept, pairs, rng, k);
            }
            throw new InvalidOperationException("redealt too many times");
        }
        public static CardGame FromHands(CardConfig cfg, List<int>[] hands, Random rng) => new CardGame(cfg, hands.Select(h => h.ToList()).ToArray(), Empty(), rng, 0);

        public int Redeals { get; }
        public IReadOnlyList<RuleRecord> Records => records;
        public IReadOnlyList<int> HandOf(Actor a) => hands[(int)a];
        public IReadOnlyList<int> InitialPairs(Actor a) => initialPairs[(int)a];       // 開局丟掉的對子種類，本來就公開
        public bool Over => left || (inAir == null && hands.Sum(h => h.Count) <= 1);
        public Actor? Loser { get { if (left || !Over) return null; int a = Array.FindIndex(hands, h => h.Count == 1); return a < 0 ? (Actor?)null : (Actor)a; } }

        // 換下一個有牌的人。全場剩一張就回傳 false
        public bool BeginTurn(out Actor who, out Actor from)
        {
            who = from = default; if (Over) return false;
            do { drawer = cfg.turnOrder[turn % cfg.turnOrder.Length]; turn++; } while (hands[(int)drawer].Count == 0);
            var rule = cfg.drawFrom.First(d => d.drawer == drawer); target = hands[(int)rule.first].Count > 0 ? rule.first : rule.ifEmpty;
            who = drawer; from = target; return true;
        }

        // raised：玩家抬高第幾張（-1＝沒抬）。選牌只交給 BlindPick，它看不到牌；只有設定檔寫的那個人（爺爺）會上當
        public int BotPick(int raised = -1) { bool can = target == Actor.Player && cfg.bait != null && drawer == cfg.bait.actor; return BlindPick.Choose(rng, hands[(int)target].Count, can ? raised : -1, can ? cfg.bait.chance : 0); }

        // 牌抽到半空中：還不知道成不成對，等放牌時才交出去
        public void Draw(int index) { if (inAir != null) throw new InvalidOperationException("a card is already in the air"); inAir = hands[(int)target][index]; hands[(int)target].RemoveAt(index); }

        public ShowEvent Place()
        {
            int card = inAir.Value; inAir = null; var hand = hands[(int)drawer]; int mate = hand.FindIndex(c => Kind(c) == Kind(card)); bool matched = mate >= 0;
            if (matched) hand.RemoveAt(mate);
            else { hand.Add(card); if (drawer != Actor.Player) Shuffle(hand, rng); }     // bot 每次收牌都重洗，沒辦法追蹤那張在哪
            records.Add(new RuleRecord(drawer, target, card, matched));
            return ShowEvent.Draw(drawer, target, matched, Kind(card));
        }

        public ShowEvent End() => ShowEvent.End(Loser ?? throw new InvalidOperationException("the game is not over"));
        public ShowEvent Leave() { left = true; inAir = null; return ShowEvent.Dissolved(); }

        static List<int>[] Empty() => Enumerable.Range(0, Actors).Select(_ => new List<int>()).ToArray();
        static void Shuffle(List<int> l, Random rng) { for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); } }
    }
}
