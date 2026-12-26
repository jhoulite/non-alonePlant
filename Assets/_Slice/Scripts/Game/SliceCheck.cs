using System;
using System.IO;
using UnityEngine;

namespace Slice
{
    // 檢查執行檔用。只有從終端機帶 -slice-check <資料夾> 開啟時才會動：自動玩一輪、記下畫面速度和聲音大小，玩完自己關掉。
    // 平常開啟（點兩下）這支程式不做任何事，也從不連網。
    public sealed class SliceCheck : MonoBehaviour
    {
        string dir; bool focus; int heard; string was = ""; float worst, sum; int frames, warm = 30; readonly float[] buf = new float[1024]; float peak;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Boot()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-slice-check"); if (i < 0 || i + 1 >= args.Length || SliceGame.Instance == null) return;
            var c = new GameObject("SliceCheck").AddComponent<SliceCheck>(); c.dir = args[i + 1]; Directory.CreateDirectory(c.dir); int s = Array.IndexOf(args, "-slice-steps"), r = Array.IndexOf(args, "-slice-route");
            var g = SliceGame.Instance; g.Steps = s < 0 ? 1 : int.Parse(args[s + 1]); g.Auto = new AutoPlayer(g, r < 0 ? Route.Full : (Route)Enum.Parse(typeof(Route), args[r + 1]), c.dir) { OnFinished = () => c.Note("DONE log=" + g.LastLog, true) }; g.Restart(Beat.Arrive, 4242);
            // -slice-focus：只煮飯，輸入交還給真的滑鼠和視窗，用來測敲到一半切到別的程式。示範那兩下由程式敲
            if (Array.IndexOf(args, "-slice-focus") >= 0) { c.focus = true; g.Auto = null; g.Input.Scripted = false; g.Restart(Beat.Cook, 8); }
            AudioListener.volume = 0.03f; c.Note($"start {Screen.width}x{Screen.height} data={Application.persistentDataPath} audio={AudioSettings.GetConfiguration().sampleRate}Hz", false);
        }
        void OnApplicationFocus(bool on) { if (focus) Note((on ? "FOCUS back" : "FOCUS lost") + $" now={SliceClock.Now:0.00}", false); }
        void Focus()
        {
            var g = SliceGame.Instance; var p = g.Sound.Played; string step = g.Flow.Current + ":" + g.Doing; if (step != was) { was = step; Note($"step {step} now={SliceClock.Now:0.00}", false); } for (; heard < p.Count; heard++) Note($"sound {p[heard].name} now={p[heard].time:0.00} focused={Application.isFocused}", false);
            bool tap = g.Doing == "try"; if (tap) { g.Input.Scripted = true; g.Input.Script(new Vector2(0.5f, 0.97f), Time.frameCount % 60 < 3); } else g.Input.Scripted = false; if (g.Flow.Current == Beat.Cards) { focus = false; Note($"rhythm {Newtonsoft.Json.JsonConvert.SerializeObject(g.Logs.rhythm)} aroma={g.Logs.aroma}", false); Note("DONE", true); }
        }
        void Update()
        {
            if (focus) Focus();
            if (warm > 0) { warm--; return; }      // 剛開啟的幾格不算
            frames++; sum += Time.unscaledDeltaTime; worst = Mathf.Max(worst, Time.unscaledDeltaTime); for (int ch = 0; ch < 2; ch++) { AudioListener.GetOutputData(buf, ch); foreach (var x in buf) peak = Mathf.Max(peak, Mathf.Abs(x)); }
            if (sum < 5) return; var g = SliceGame.Instance; Note($"t={SliceClock.Now:0} beat={g.Flow.Current} fps={frames / sum:0} worst={worst * 1000:0}ms peak={peak:0.0000}", false); frames = 0; sum = worst = peak = 0;
        }
        void Note(string s, bool quit) { File.AppendAllText(Path.Combine(dir, "check.log"), $"{DateTime.Now:HH:mm:ss} {s}\n"); if (quit) Invoke(nameof(Bye), 1); }
        void Bye() => Application.Quit();
    }
}
