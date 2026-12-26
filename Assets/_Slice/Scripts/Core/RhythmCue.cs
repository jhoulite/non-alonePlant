using System;
using System.Collections.Generic;
using System.Linq;

namespace Slice
{
    public enum DemoCall { None, Retap, GiveUp }

    // 示範輪等玩家敲：多久沒敲，陌生人再敲一次；再久就往下。每敲到一下重新算。
    public sealed class DemoWait
    {
        const double Fallback = 60, Epsilon = 1e-6; readonly float[] retap; readonly double giveUp; int given; double idle;
        public DemoWait(RhythmConfig cfg) { retap = cfg.demoRetapSec ?? new float[0]; giveUp = cfg.demoGiveUpSec > 0 ? cfg.demoGiveUpSec : Fallback; }
        public void Tap() { idle = 0; given = 0; }
        public DemoCall Tick(double dt)
        {
            idle += dt; if (idle >= giveUp - Epsilon) return DemoCall.GiveUp;
            if (given < retap.Length && idle >= retap[given] - Epsilon) { given++; return DemoCall.Retap; } return DemoCall.None;
        }
    }

    // 畫面上的提示只看時間，不看玩家敲得怎樣
    public static class RhythmCue
    {
        // 外圈往內縮：1＝剛出現，0＝貼上、該敲了，-1＝沒有在縮
        public static double Approach(double t, double at, double preview) { double left = at - t; return left < -1e-9 || left > preview + 1e-9 ? -1 : Math.Min(1, left / preview); }
        // 減少動態：不縮，改成圈的邊分三次變粗
        public static int EdgeSteps(double approach) => approach < 0 ? 0 : approach > 2 / 3.0 ? 1 : approach > 1 / 3.0 ? 2 : 3;
        // t：從陌生人這一句的第一拍算起。提早 preview 秒亮起，玩家的句子結束就暗
        public static bool PlayersTurn(double t, double phrase, double preview) => t >= phrase - preview && t < 2 * phrase;
    }

    // 哪一刻要出什麼聲音（音樂之神「第五版提示聲」）
    public static class RhythmScore
    {
        static double Beat(RhythmConfig c) => 60.0 / c.bpm;
        // 示範輪不計時，所以沒有底拍，只有陌生人敲的和「換你」
        public static IEnumerable<(double at, string sound)> Demo(RhythmConfig cfg, int[] beats, double start) => Round(cfg, beats, start).Where(x => x.sound != "beat_pulse");
        // start：預備拍結束、陌生人第一拍的時間
        public static IEnumerable<(double at, string sound)> LeadIn(RhythmConfig cfg, double start) => Enumerable.Range(0, cfg.leadInBeats).Select(i => (start - (cfg.leadInBeats - i) * Beat(cfg), "beat_lead"));
        public static IEnumerable<(double at, string sound)> Round(RhythmConfig cfg, int[] beats, double start)
        {
            for (int i = 0; i < 2 * cfg.beatsPerPhrase; i++) yield return (start + i * Beat(cfg), "beat_pulse");
            foreach (int b in beats) yield return (start + b * Beat(cfg), "pot_tap_stranger");
            yield return (start + (cfg.beatsPerPhrase - 1) * Beat(cfg), "turn_cue");
        }
    }

    // 還沒播的聲音。快到的時候才交出去排程，中途離開時清掉就不會再響
    public sealed class CueQueue
    {
        readonly List<(double at, string sound)> waiting = new List<(double, string)>();
        public void Add(IEnumerable<(double at, string sound)> cues) => waiting.AddRange(cues);
        public void Clear() => waiting.Clear();
        public List<(double at, string sound)> Due(double now, double ahead) { var due = waiting.Where(x => x.at <= now + ahead).OrderBy(x => x.at).ToList(); waiting.RemoveAll(x => x.at <= now + ahead); return due; }
    }
}
