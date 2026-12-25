using System;
using System.Collections.Generic;

namespace Slice
{
    public sealed class FireConfig
    {
        public Power firePower; public double fireGroupVolume; public Bed bed; public Crackle crackle; public LogSound log;
        public sealed class Power { public double @base, breathDb, min, max; public double[] breathPeriodSeconds; public LogCurve log; }
        public sealed class LogCurve { public double startDelay, gain, rise, decay; }
        public sealed class Bed { public string clip; public double volume; }
        public sealed class Boost { public double gain, decay; }
        public sealed class Crackle { public double startsPerSecond, chainProbability, chainGapMinSeconds, chainGapMeanExtraSeconds, popProbability, volumeScale, sizeBase, paretoAlpha, popSizeMultiplier; public int smallClips, popClips; public Boost[] afterLog; }
        public sealed class LogSound { public int clips; public double volume; }
    }

    // 火勢＝呼吸 × 添柴。燈光和火聲都只讀 Value，這裡是唯一的來源。
    public sealed class FirePower
    {
        readonly FireConfig.Power cfg; readonly Random rng; readonly List<double> landed = new List<double>();
        double now, from, to, t0, t1;                                     // 呼吸：在隨機目標之間平滑漂移

        public FirePower(FireConfig cfg, int seed) { this.cfg = cfg.firePower; rng = new Random(seed); NextBreath(); Update(); }
        public double Value { get; private set; }
        public double SinceLog => landed.Count == 0 ? double.PositiveInfinity : now - landed[landed.Count - 1] - cfg.log.startDelay;

        public void AddLog() => landed.Add(now);
        public void Tick(double dt) { now += dt; while (now >= t1) NextBreath(); Update(); }

        void NextBreath()
        {
            from = to; to = (rng.NextDouble() * 2 - 1) * cfg.breathDb; double lo = cfg.breathPeriodSeconds[0], hi = cfg.breathPeriodSeconds[1];
            t0 = t1; t1 = t0 + (lo + (hi - lo) * rng.NextDouble()) * 0.5;       // 一起一伏算一次，所以每段是半個週期
        }
        void Update()
        {
            double x = (now - t0) / (t1 - t0); double breath = from + (to - from) * x * x * (3 - 2 * x), log = 1;
            foreach (var l in landed) log = Math.Max(log, LogFactor(cfg.log, now - l - cfg.log.startDelay));
            Value = Math.Min(cfg.max, Math.Max(cfg.min, cfg.@base * Math.Pow(10, breath / 20) * log));
        }
        public static double LogFactor(FireConfig.LogCurve c, double s) => s <= 0 ? 1 : 1 + c.gain * (1 - Math.Exp(-s / c.rise)) * Math.Exp(-s / c.decay);
    }
}
