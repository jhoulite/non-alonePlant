using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Slice
{
    // 挑同一種聲音的不同版本。只收得到「哪一種動作」，用自己的亂數，不和發牌共用。
    public sealed class VariantPicker
    {
        readonly System.Random rng; readonly Dictionary<string, int> last = new Dictionary<string, int>();
        public VariantPicker(int seed) { rng = new System.Random(seed); }
        public int Next(string kind, int count)
        {
            if (count <= 1) return 0; last.TryGetValue(kind, out int prev); bool any = last.ContainsKey(kind);
            int i = any ? rng.Next(count - 1) : rng.Next(count); if (any && i >= prev) i++; last[kind] = i; return i;
        }
    }

    public sealed class SliceAudio
    {
        sealed class Voice { public AudioSource src; public double until; public float fade = 1; public bool stopping; }
        readonly SliceLibrary lib; readonly FireConfig fire; readonly FirePower power; readonly Dictionary<string, float> volume = new Dictionary<string, float>(); readonly Dictionary<string, List<AudioClip>> kinds = new Dictionary<string, List<AudioClip>>();
        readonly AudioSource bed, wind, bubble; readonly Voice[] sfx, crackle; readonly VariantPicker picker = new VariantPicker(4711); readonly System.Random rng = new System.Random(977); readonly GameObject go; float bubbleW, bubbleTarget, near = 0.3f; double nextCrackle;
        public float Master = 1, Near = 0.3f;                                    // Near：0 遠處、1 坐在火邊
        public readonly List<(double time, string name)> Played = new List<(double, string)>();

        public SliceAudio(SliceLibrary lib, FireConfig fire, FirePower power, Vector3 firePos)
        {
            this.lib = lib; this.fire = fire; this.power = power; go = new GameObject("Audio"); go.transform.position = firePos;
            foreach (var c in JObject.Parse(lib.sfx.text)["clips"]) { string n = (string)c["clip"]; volume[Kind(n)] = (float)c["volume"]; }
            foreach (var c in lib.clips) { string k = Kind(c.name); if (!kinds.TryGetValue(k, out var l)) kinds[k] = l = new List<AudioClip>(); l.Add(c); }
            AudioSource Src(AudioClip clip, bool loop) { var s = go.AddComponent<AudioSource>(); s.clip = clip; s.loop = loop; s.playOnAwake = false; s.spatialBlend = 0; s.volume = 0; if (loop) s.Play(); return s; }
            bed = Src(lib.Clip(fire.bed.clip), true); wind = Src(lib.Clip("wind_loop"), true); bubble = Src(lib.Clip("pot_bubble_loop"), true);
            sfx = Enumerable.Range(0, 14).Select(_ => new Voice { src = Src(null, false) }).ToArray(); crackle = Enumerable.Range(0, 16).Select(_ => new Voice { src = Src(null, false) }).ToArray();
        }
        static string Kind(string clip) { int i = clip.LastIndexOf('_'); return i > 0 && int.TryParse(clip.Substring(i + 1), out _) ? clip.Substring(0, i) : clip; }

        public void Bubble(bool on) => bubbleTarget = on ? 1 : 0;
        public void Play(string kind) => PlayAt(kind, -1);
        public void PlayAt(string kind, double dsp)
        {
            if (!kinds.TryGetValue(kind, out var l)) { Debug.LogError("missing sound " + kind); return; }
            Played.Add((SliceClock.Now, kind)); if (!SliceClock.RealTime) return; Start(sfx, l[picker.Next(kind, l.Count)], volume.TryGetValue(kind, out float v) ? v : 0.5f, dsp);
        }
        void Start(Voice[] pool, AudioClip clip, float vol, double dsp)
        {
            double now = AudioSettings.dspTime; var x = pool.OrderBy(p => p.until).First(); x.stopping = false; x.fade = 1; x.src.Stop(); x.src.clip = clip; x.src.volume = vol * Master; x.until = Math.Max(now, dsp) + clip.length;
            if (dsp > now) x.src.PlayScheduled(dsp); else x.src.Play();
        }
        // 中途離開：短音效 0.1 秒內淡掉並取消排程，火和風不停
        public void StopSfx() { foreach (var v in sfx) v.stopping = true; bubbleTarget = 0; bubbleW = Mathf.Min(bubbleW, 0.3f); }
        public bool SfxSilent => sfx.All(v => !v.src.isPlaying || v.src.volume < 0.001f) ;
        public void AddLog() { power.AddLog(); Played.Add((SliceClock.Now, "fire_log")); if (SliceClock.RealTime) Start(sfx, kinds["fire_log"][picker.Next("fire_log", fire.log.clips)], (float)(fire.log.volume * fire.fireGroupVolume) * Mathf.Lerp(0.35f, 1, near), -1); }

        public void Tick(float dt)
        {
            near = Mathf.Lerp(near, Near, Ease.Follow(0.8f, dt)); float fireMix = Mathf.Lerp(0.35f, 1, near), windMix = Mathf.Lerp(1, 0.25f, near); float p = (float)power.Value;
            bed.volume = Mathf.Min(1, p * (float)(fire.fireGroupVolume * fire.bed.volume) * fireMix) * Master; wind.volume = volume["wind_loop"] * windMix * Master;
            bubbleW = Mathf.MoveTowards(bubbleW, bubbleTarget, dt); bubble.volume = volume["pot_bubble_loop"] * bubbleW * Master;
            foreach (var v in sfx) if (v.stopping) { v.fade -= dt / 0.1f; v.src.volume *= Mathf.Clamp01(v.fade); if (v.fade <= 0) { v.src.Stop(); v.stopping = false; v.until = 0; } }
            if (!SliceClock.RealTime) return; double now = AudioSettings.dspTime; if (nextCrackle < now - 1) nextCrackle = now;
            while (nextCrackle < now + 0.12) { Crackle(nextCrackle, fireMix); double s = Math.Max(0, power.SinceLog), boost = 1; if (!double.IsInfinity(power.SinceLog) && power.SinceLog > 0) foreach (var b in fire.crackle.afterLog) boost += b.gain * Math.Exp(-s / b.decay); nextCrackle += -Math.Log(1 - rng.NextDouble()) / (fire.crackle.startsPerSecond * boost); }
        }
        void Crackle(double at, float mix)
        {
            var c = fire.crackle;
            do
            {
                bool pop = rng.NextDouble() < c.popProbability; string k = pop ? "fire_pop" : "fire_crackle"; double pareto = Math.Pow(1 - rng.NextDouble(), -1 / c.paretoAlpha); float vol = (float)(fire.fireGroupVolume * c.volumeScale * Math.Min(1, c.sizeBase * pareto * (pop ? c.popSizeMultiplier : 1)));
                Start(crackle, kinds[k][picker.Next(k, kinds[k].Count)], vol * mix, at); at += c.chainGapMinSeconds - Math.Log(1 - rng.NextDouble()) * c.chainGapMeanExtraSeconds;
            } while (rng.NextDouble() < c.chainProbability);
        }
    }
}
