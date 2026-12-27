using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Slice
{
    // 太陽的長影子現在多長、還剩多少。只算數字，不碰畫面。
    // 平常：越晚越長，後段變淡，入夜前消失。減少動態：長度固定，只有淡入淡出；玩到一半切換時，先淡掉、看不見才換長度、再淡回來
    public sealed class SunShadow
    {
        readonly JToken cfg, reduced; bool started, still; float hold = 1;
        public bool On; public float LengthM { get; private set; } public float Kept { get; private set; }
        public SunShadow(JToken cfg) { this.cfg = cfg; reduced = cfg["reduced"]; On = (bool)cfg["on"]; }

        public void Tick(float dark, bool reduce, float dt)
        {
            float left = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(cfg.F("fadeFrom"), cfg.F("goneAt"), dark)); if (!started || left <= 0) { started = true; still = reduce; hold = 1; }
            hold = Mathf.MoveTowards(hold, still == reduce ? 1 : 0, dt / reduced.F("swapSec")); if (hold <= 0) still = reduce;
            if (still == reduce) LengthM = still ? reduced.F("lengthM") : Mathf.Lerp(cfg.F("startM"), cfg.F("longM"), Mathf.Clamp01(dark / cfg.F("longAtDark"))); Kept = On ? hold * left : 0;
        }
    }
}
