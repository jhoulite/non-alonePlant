using System;
using System.Collections.Generic;
using System.Linq;

namespace Slice
{
    public readonly struct RhythmPress
    {
        public readonly bool Hit; public readonly int Beat; public readonly double OffsetSec;     // Beat＝第幾拍（從 0 算）；負的 Offset 是早按
        public RhythmPress(bool hit, int beat, double offsetSec) { Hit = hit; Beat = beat; OffsetSec = offsetSec; }
    }

    // 共煮：一句 4 拍，陌生人敲、玩家回。時間都由外面的音訊時鐘給，這裡只判定。
    // 前 demoRounds 輪是示範：什麼時候敲都算對，不算香氣，也不算進「變簡單」。時間軸從示範之後開始。
    public sealed class RhythmSession
    {
        const double Epsilon = 1e-6;                       // 剛好在邊界上也算合拍
        readonly RhythmConfig cfg; readonly List<int> hits = new List<int>(), targets = new List<int>(); readonly List<int> left = new List<int>(); double shownAroma;

        public RhythmSession(RhythmConfig cfg) { this.cfg = cfg; shownAroma = cfg.aromaBase; Beats = new int[0]; Round = -1; }

        public double BeatSec => 60.0 / cfg.bpm;
        double PhraseSec => BeatSec * cfg.beatsPerPhrase;
        public double RoundStart(int r) => cfg.leadInBeats * BeatSec + 2 * PhraseSec * (r - cfg.demoRounds);
        public double ResponseStart(int r) => RoundStart(r) + PhraseSec;
        public double TotalSec => RoundStart(cfg.rounds.Length);
        public int RoundCount => cfg.rounds.Length;

        public int Round { get; private set; }
        public bool Demo => Round >= 0 && Round < cfg.demoRounds;
        public int[] Beats { get; private set; }
        public int Hits { get; private set; }
        public int Left => left.Count;                     // 還有幾個圈沒敲到

        public void BeginRound()
        {
            Round++; int n = cfg.easyAfterZeroHitRounds;
            bool easy = hits.Count >= n && hits.Skip(hits.Count - n).All(h => h == 0);
            Beats = easy ? cfg.easyBeats : cfg.rounds[Round].beats; RestartRound();
        }
        public void RestartRound() { Hits = 0; left.Clear(); left.AddRange(Beats); }

        // t：從回應第一拍起算的秒數
        public RhythmPress Press(double t)
        {
            t -= cfg.inputLatencyOffsetSec; if (left.Count == 0) return default;
            if (Demo) { int next = left.Min(); left.Remove(next); return new RhythmPress(true, next, 0); }
            int beat = left.OrderBy(b => Math.Abs(b * BeatSec - t)).First(); double off = t - beat * BeatSec;
            if (Math.Abs(off) > cfg.hitWindowSec + Epsilon) return new RhythmPress(false, beat, off);
            left.Remove(beat); Hits++; return new RhythmPress(true, beat, off);
        }
        public void EndRound() { if (!Demo) { hits.Add(Hits); targets.Add(Beats.Length); } Hits = 0; Beats = new int[0]; left.Clear(); }

        // 還沒玩到的輪次先照原本的拍點數估，所以只增不減；全部結束時就是規格的公式
        public double Aroma
        {
            get
            {
                bool open = Beats.Length > 0 && !Demo; int h = hits.Sum() + (open ? Hits : 0), all = targets.Sum() + (open ? Beats.Length : 0);
                for (int r = cfg.demoRounds + targets.Count + (open ? 1 : 0); r < cfg.rounds.Length; r++) all += cfg.rounds[r].beats.Length;
                return shownAroma = Math.Max(shownAroma, cfg.aromaBase + (cfg.aromaMax - cfg.aromaBase) * h / all);
            }
        }
    }
}
