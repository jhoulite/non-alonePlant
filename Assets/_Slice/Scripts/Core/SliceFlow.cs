using System.Collections.Generic;

namespace Slice
{
    public enum Beat { Arrive = 1, Firewood = 2, Ask = 3, Cook = 4, Cards = 5, Farewell = 6, Ended = 7 }

    // 六拍的順序。離開從任何一拍都直接接到離別；拍 2–5 可以跳過。
    public sealed class SliceFlow
    {
        readonly List<Beat> skipped = new List<Beat>();
        public Beat Current { get; private set; } = Beat.Arrive;
        public bool Far { get; private set; }
        public bool PlayerLeft => LeftDuring != null;
        public Beat? LeftDuring { get; private set; }
        public IReadOnlyList<Beat> Skipped => skipped;
        public bool CanSkip => Current >= Beat.Firewood && Current <= Beat.Cards;

        public void Sit(bool far) { if (Current != Beat.Arrive) return; Far = far; Current = Beat.Firewood; }
        public void Complete() { if (Current < Beat.Ended) Current++; }
        public void Skip()
        {
            if (!CanSkip) return;
            skipped.Add(Current); Current++;      // 一次只跳一拍；跳過拍 3 時陌生人自己放食材，照樣一起煮
        }
        public void Join() => Far = false;
        public void Leave() { if (PlayerLeft || Current >= Beat.Ended) return; LeftDuring = Current; Current = Beat.Farewell; }
    }
}
