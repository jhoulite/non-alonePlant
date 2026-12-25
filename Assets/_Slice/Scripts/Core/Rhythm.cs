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
    public sealed class RhythmSession
    {
        const double Epsilon = 1e-6;                       // 剛好 0.2 秒也算合拍
        readonly RhythmConfig cfg; readonly List<int> hits = new List<int>(), targets = new List<int>(); readonly List<int> left = new List<int>(); double shownAroma;

        public RhythmSession(RhythmConfig cfg) { this.cfg = cfg; shownAroma = cfg.aromaBase; Beats = new int[0]; Round = -1; }

        public double BeatSec => 60.0 / cfg.bpm;
        double PhraseSec => BeatSec * cfg.beatsPerPhrase;
        public double RoundStart(int r) => cfg.leadInBeats * BeatSec + 2 * PhraseSec * r;
        public double ResponseStart(int r) => RoundStart(r) + PhraseSec;
        public double TotalSec => RoundStart(cfg.rounds.Length);
        public int RoundCount => cfg.rounds.Length;

        public int Round { get; private set; }
        public int[] Beats { get; private set; }
        public int Hits { get; private set; }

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
            int beat = left.OrderBy(b => Math.Abs(b * BeatSec - t)).First(); double off = t - beat * BeatSec;
            if (Math.Abs(off) > cfg.hitWindowSec + Epsilon) return new RhythmPress(false, beat, off);
            left.Remove(beat); Hits++; return new RhythmPress(true, beat, off);
        }
        public void EndRound() { hits.Add(Hits); targets.Add(Beats.Length); Hits = 0; Beats = new int[0]; left.Clear(); }

        // 還沒玩到的輪次先照原本的拍點數估，所以只增不減；全部結束時就是規格的公式
        public double Aroma
        {
            get
            {
                bool open = Beats.Length > 0; int h = hits.Sum() + Hits, all = targets.Sum() + (open ? Beats.Length : 0);
                for (int r = targets.Count + (open ? 1 : 0); r < cfg.rounds.Length; r++) all += cfg.rounds[r].beats.Length;
                return shownAroma = Math.Max(shownAroma, cfg.aromaBase + (cfg.aromaMax - cfg.aromaBase) * h / all);
            }
        }
    }
}
