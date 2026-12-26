using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Slice
{
    // 只存本機，不含姓名、帳號、裝置識別，不上傳。牌局規則（有鬼的位置）和其他紀錄分成兩個檔。
    public sealed class SliceLogs
    {
        public sealed class WaitRow { public int beat; public string step, hint; public double sec; public bool byStranger; }      // 每個等玩家的地方：幾秒動手、出到哪一層提示、是不是陌生人代做
        public sealed class BeatRow { public int beat; public double start, end; public bool skipped; public double firstValidInput = -1; public int longPauses, hintGentle, hintPoint, hintIcon; }
        public sealed class GestureRow { public double time; public int beat; public string gesture; public bool sent; }
        public sealed class RhythmRow { public bool demo, byStranger; public int demoTaps; public int[] beats; public int hits; public List<int> offsetsMs = new List<int>(); }
        public sealed class ShowRow { public double time; public string type, drawer, target, step, action, sound, loser; public bool matched; public int pairKind = -1; }
        public sealed class DrawRow { public string drawer, target; public int card; public bool matched; public double thinkSec = -1; public int drawCancels, raised = -1, raisedCard = -1, raiseSwaps; public bool raisedTaken; }      // raised：鎖定時玩家抬高第幾張（從 0 算，-1＝沒抬）；raisedCard：那張的編號（0＝鬼）；raiseSwaps：換過幾次；raisedTaken：是不是那張被拿走

        public int version = 1; public int seed; public List<BeatRow> beats = new List<BeatRow>(); public List<WaitRow> waits = new List<WaitRow>(); public List<GestureRow> gestures = new List<GestureRow>(); public List<RhythmRow> rhythm = new List<RhythmRow>(); public double aroma = -1; public List<ShowRow> cardShow = new List<ShowRow>(); public int leaveBeat = -1; public double leaveTime = -1; public string farewellChoice = "none"; public bool satFar;
        [JsonIgnore] public int redeals; [JsonIgnore] public List<DrawRow> draws = new List<DrawRow>(); [JsonIgnore] public string loser = ""; [JsonIgnore] public double playerOutAt = -1, cardsEndedAt = -1;

        public string Save(string dir)
        {
            Directory.CreateDirectory(dir); string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"); string main = Path.Combine(dir, stamp + "_遊玩.json");
            File.WriteAllText(main, JsonConvert.SerializeObject(this, Formatting.Indented)); File.WriteAllText(Path.Combine(dir, stamp + "_牌局規則.json"), JsonConvert.SerializeObject(new { version, seed, redeals, draws, loser, playerOutWaitSec = playerOutAt < 0 || cardsEndedAt < 0 ? 0 : cardsEndedAt - playerOutAt }, Formatting.Indented)); return main;
        }
    }
}
