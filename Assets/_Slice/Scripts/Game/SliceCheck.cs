using System;
using System.IO;
using UnityEngine;

namespace Slice
{
    // 檢查執行檔用。只有從終端機帶 -slice-check <資料夾> 開啟時才會動：自動玩一輪、記下畫面速度和聲音大小，玩完自己關掉。
    // 平常開啟（點兩下）這支程式不做任何事，也從不連網。
    public sealed class SliceCheck : MonoBehaviour
    {
        string dir; float worst, sum; int frames, warm = 30; readonly float[] buf = new float[1024]; float peak;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Boot()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-slice-check"); if (i < 0 || i + 1 >= args.Length || SliceGame.Instance == null) return;
            var c = new GameObject("SliceCheck").AddComponent<SliceCheck>(); c.dir = args[i + 1]; Directory.CreateDirectory(c.dir); int s = Array.IndexOf(args, "-slice-steps"), r = Array.IndexOf(args, "-slice-route");
            var g = SliceGame.Instance; g.Steps = s < 0 ? 1 : int.Parse(args[s + 1]); g.Auto = new AutoPlayer(g, r < 0 ? Route.Full : (Route)Enum.Parse(typeof(Route), args[r + 1]), c.dir) { OnFinished = () => c.Note("DONE log=" + g.LastLog, true) }; g.Restart(Beat.Arrive, 4242);
            AudioListener.volume = 0.03f; c.Note($"start {Screen.width}x{Screen.height} data={Application.persistentDataPath} audio={AudioSettings.GetConfiguration().sampleRate}Hz", false);
        }
        void Update()
        {
            if (warm > 0) { warm--; return; }      // 剛開啟的幾格不算
            frames++; sum += Time.unscaledDeltaTime; worst = Mathf.Max(worst, Time.unscaledDeltaTime); for (int ch = 0; ch < 2; ch++) { AudioListener.GetOutputData(buf, ch); foreach (var x in buf) peak = Mathf.Max(peak, Mathf.Abs(x)); }
            if (sum < 5) return; var g = SliceGame.Instance; Note($"t={SliceClock.Now:0} beat={g.Flow.Current} fps={frames / sum:0} worst={worst * 1000:0}ms peak={peak:0.0000}", false); frames = 0; sum = worst = peak = 0;
        }
        void Note(string s, bool quit) { File.AppendAllText(Path.Combine(dir, "check.log"), $"{DateTime.Now:HH:mm:ss} {s}\n"); if (quit) Invoke(nameof(Bye), 1); }
        void Bye() => Application.Quit();
    }
}
