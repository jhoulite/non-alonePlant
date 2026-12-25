namespace Slice
{
    public enum ShowType { Draw, End, Dissolved }

    // 演出程式只收得到這些。抽到鬼＝Matched false、PairKind -1，和一般沒成對完全相同。
    public readonly struct ShowEvent
    {
        public readonly ShowType Type; public readonly Actor Drawer, Target, Loser; public readonly bool Matched; public readonly int PairKind;
        ShowEvent(ShowType type, Actor drawer, Actor target, Actor loser, bool matched, int pairKind) { Type = type; Drawer = drawer; Target = target; Loser = loser; Matched = matched; PairKind = pairKind; }
        public static ShowEvent Draw(Actor drawer, Actor target, bool matched, int pairKind) => new ShowEvent(ShowType.Draw, drawer, target, default, matched, matched ? pairKind : -1);
        public static ShowEvent End(Actor loser) => new ShowEvent(ShowType.End, default, default, loser, false, -1);
        public static ShowEvent Dissolved() => new ShowEvent(ShowType.Dissolved, default, default, default, false, -1);
    }
}
