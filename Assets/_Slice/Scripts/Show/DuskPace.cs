using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Slice
{
    // 入夜進度：0＝黃昏，1＝夜晚。每一拍有自己的目標和速度（走完 0 到 1 要幾秒），走到就停
    public sealed class DuskPace
    {
        readonly float[] at, sec; float pace;
        public float Dark { get; private set; } public float Target { get; private set; }
        public DuskPace(JToken light) { at = light["duskAtBeat"].ToObject<float[]>(); sec = light["easeSecAtBeat"].ToObject<float[]>(); pace = sec[0]; }

        public void Go(int beat) { int i = Mathf.Clamp(beat, 1, at.Length) - 1; Target = at[i]; pace = sec[i]; }
        public void Head(float target) => Target = target;                                   // 檢查用：換目標，速度不變
        public void Jump(float v) => Dark = Target = v;
        public void JumpTo(int beat) { Go(beat); Dark = Target; }
        public void Tick(float dt) => Dark = Mathf.MoveTowards(Dark, Target, dt / pace);
    }
}
