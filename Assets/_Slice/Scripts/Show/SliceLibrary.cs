using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Slice
{
    // 切片用到的素材清單。由 _slice_tools/build_slice.cs 填好，執行時照名稱取用。
    public sealed class SliceLibrary : ScriptableObject
    {
        public GameObject[] models; public Texture2D[] textures; public AudioClip[] clips; public Material[] materials;
        public TextAsset balance, layout, flow, fire, sfx; public UnityEngine.Rendering.VolumeProfile post;

        static T Find<T>(T[] all, string name) where T : Object { var x = all.FirstOrDefault(a => a != null && a.name == name); if (x == null) Debug.LogError("missing asset: " + name); return x; }
        public GameObject Model(string n) => Find(models, n);
        public Texture2D Tex(string n) => Find(textures, n);
        public Material Mat(string n) => Find(materials, n);
        public AudioClip Clip(string n) => Find(clips, n);
    }

    public static class J
    {
        public static Vector3 V3(this JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]);
        public static Color Linear(this JToken t) => new Color((float)t[0], (float)t[1], (float)t[2]).gamma;     // 規格寫線性值
        public static float F(this JToken t, string key) => (float)t[key];
    }

    // 全切片共用的時間。加速試玩時一個畫面跑很多小步，所以大家都用這裡的 Now／Dt，不直接用 Time。
    // 「減少動態」：鏡頭瞬切，東西不起伏，圖示和按鈕不彈跳；提示改成亮一圈
    public static class Motion { public static bool Reduce; }

    // 畫面範圍：構圖以 16:9 確認過，介面支援到 19.5:9。比較方的螢幕上下留黑邊，更寬的左右留黑邊。
    public static class Frame
    {
        public static Rect For(float w, float h) { float a = w / h, t = Mathf.Clamp(a, 16f / 9, 19.5f / 9); return Mathf.Abs(a - t) < 0.002f ? new Rect(0, 0, 1, 1) : a < t ? new Rect(0, (1 - a / t) / 2, 1, a / t) : new Rect((1 - t / a) / 2, 0, t / a, 1); }
    }

    public static class SliceClock
    {
        public static double Now { get; private set; }
        public static bool RealTime = true;                                       // 只有即時播放才用音訊時鐘
        static double dsp;
        public static void Reset() { Now = 0; dsp = AudioSettings.dspTime; }
        public static void Tick(float dt) => Now += dt;
        // 音訊時鐘每 20 毫秒左右才跳一次，用畫面時間補平
        public static void TickAudio(float unscaledDt) { dsp += unscaledDt; double real = AudioSettings.dspTime; dsp = System.Math.Abs(dsp - real) > 0.05 ? real : dsp + (real - dsp) * 0.1; }
        public static double Music => RealTime ? dsp : Now;
    }

    public static class Ease
    {
        public static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        public static float Env(float t, float edge = 0.22f) => Smooth(Mathf.Min(t, 1 - t) / edge);      // 起、停、收
        public static float Follow(float perSec, float dt) => 1 - Mathf.Exp(-perSec * dt);
    }
}
