using System.Collections.Generic;
using System.Linq;

namespace Slice
{
    public enum HintLevel { None, Open, Gentle, Point, Icon }

    // 只在輪到玩家、可以操作時計時；一操作就重新算。每個等待點：該點的東西先動一次，之後持續動、陌生人指一次、圖示一次，然後安靜。
    public sealed class HintTimer
    {
        readonly HintsConfig cfg; readonly bool gentleOnly, soft; HintLevel given; bool pointUsed, iconUsed; readonly List<float> pauses = new List<float>();

        // soft：拍 1，不先動也不指，只有持續動和圖示
        public HintTimer(HintsConfig cfg, int beat) { this.cfg = cfg; gentleOnly = cfg.gentleOnlyBeats.Contains(beat); soft = cfg.softBeats.Contains(beat); }
        public float Idle { get; private set; }

        public HintLevel Tick(float dt, bool waitingForPlayer)
        {
            if (!waitingForPlayer) return HintLevel.None;
            Idle += dt; var next = given + 1; if (next == HintLevel.Open && (gentleOnly || soft || cfg.openSec <= 0)) next = HintLevel.Gentle; if (next == HintLevel.Point && (soft || pointUsed)) next = HintLevel.Icon;
            if (next > HintLevel.Icon || (gentleOnly && next > HintLevel.Gentle) || (next == HintLevel.Icon && iconUsed)) return HintLevel.None;
            float at = next == HintLevel.Open ? cfg.openSec : next == HintLevel.Gentle ? cfg.gentleSec : next == HintLevel.Point ? cfg.strangerPointSec : cfg.iconSec;
            if (Idle < at) return HintLevel.None;
            if (next == HintLevel.Point) pointUsed = true; if (next == HintLevel.Icon) iconUsed = true;
            return given = next;
        }
        public void NewWait() { Idle = 0; given = HintLevel.None; pointUsed = iconUsed = false; }      // 換到下一個等待點
        public void Touch() { pauses.Add(Idle); Idle = 0; given = HintLevel.None; }                     // 有操作但還沒做到該做的事
        public void ValidInput() { Touch(); pointUsed = false; }
        public int LongPauses(float sec) => pauses.Count(p => p > sec) + (Idle > sec ? 1 : 0);
    }
}
