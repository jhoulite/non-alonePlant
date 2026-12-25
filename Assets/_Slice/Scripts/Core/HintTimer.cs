using System.Collections.Generic;
using System.Linq;

namespace Slice
{
    public enum HintLevel { None, Open, Gentle, Point, Icon }

    // 只在輪到玩家時計時；一操作就歸零。開頭先讓該點的東西動一次（拍 1 沒有），圖示每一拍最多出現一次，之後安靜。
    public sealed class HintTimer
    {
        readonly HintsConfig cfg; readonly bool gentleOnly; HintLevel given; bool iconUsed; readonly List<float> pauses = new List<float>();

        public HintTimer(HintsConfig cfg, int beat) { this.cfg = cfg; gentleOnly = cfg.gentleOnlyBeats.Contains(beat); }
        public float Idle { get; private set; }

        public HintLevel Tick(float dt, bool waitingForPlayer)
        {
            if (!waitingForPlayer) return HintLevel.None;
            Idle += dt; var next = given + 1; if (gentleOnly && next == HintLevel.Open) next = HintLevel.Gentle;
            if (next > HintLevel.Icon || (gentleOnly && next > HintLevel.Gentle) || (next == HintLevel.Icon && iconUsed)) return HintLevel.None;
            float at = next == HintLevel.Open ? cfg.openSec : next == HintLevel.Gentle ? cfg.gentleSec : next == HintLevel.Point ? cfg.strangerPointSec : cfg.iconSec;
            if (Idle < at) return HintLevel.None;
            if (next == HintLevel.Icon) iconUsed = true;
            return given = next;
        }
        public void ValidInput() { pauses.Add(Idle); Idle = 0; given = HintLevel.None; }
        public int LongPauses(float sec) => pauses.Count(p => p > sec) + (Idle > sec ? 1 : 0);
    }
}
