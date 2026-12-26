using System;

namespace Slice
{
    // 別人從玩家手上抽哪一張。只收得到「有幾張、抬的是第幾張（-1＝沒抬）」，拿不到牌的內容。
    // 兩個亂數每次都用掉，所以抬不抬都不會影響後面的牌局。
    public static class BlindPick
    {
        public static int Choose(Random rng, int count, int raised, double chance) { double roll = rng.NextDouble(); int any = rng.Next(count); return raised >= 0 && raised < count && roll < chance ? raised : any; }
    }

    public enum HandTap { None, Raised, Lowered, Refused }

    // 被抽之前，玩家可以抬高自己的一張牌：點一下抬起，再點放下，點別張就換。只管第幾張，不知道牌的內容。
    public sealed class HandRaise
    {
        int pressed = -1; bool any;
        public int Raised { get; private set; } = -1;
        public int Cursor { get; private set; } = -1;      // 鍵盤選到哪一張
        public int Pressing { get; private set; } = -1;    // 手指現在按在哪一張
        public int Swaps { get; private set; }             // 抬過第一張之後，又換了幾次
        public bool Locked { get; private set; }
        public bool Holding => pressed >= 0;

        public HandTap Step(int over, int count, bool press, bool release)
        {
            if (press) { pressed = over; if (over >= 0) Cursor = -1; }
            Pressing = Holding && !release ? over : -1; if (!release) return HandTap.None; bool mine = Holding; pressed = -1; return mine && over >= 0 && over < count ? Tap(over) : HandTap.None;
        }
        HandTap Tap(int i)
        {
            if (Locked) return HandTap.Refused; if (Raised == i) { Raised = -1; return HandTap.Lowered; }
            if (any) Swaps++; any = true; Raised = i; return HandTap.Raised;
        }
        public void Move(int dir, int count) { if (count > 0) Cursor = Cursor < 0 ? count / 2 : Math.Max(0, Math.Min(count - 1, Cursor + dir)); }
        public HandTap Toggle(int count) => Cursor < 0 || Cursor >= count ? HandTap.None : Tap(Cursor);
        public void Lock() { Locked = true; pressed = Pressing = -1; }                     // 對方的手伸出來了：之後再抬或放下，這次都不算
        public void Reset() { Locked = any = false; Raised = Cursor = Pressing = pressed = -1; Swaps = 0; }      // 抽完了，抬著的牌自己放下
    }
}
