using System.Collections.Generic;
using Newtonsoft.Json;

namespace Slice
{
    public enum Actor { Stranger, Grandpa, Player }

    // slice_balance.json 的對應。數字只從檔案來，程式不寫死。
    public sealed class Balance
    {
        public CardConfig card;
        public RhythmConfig rhythm;
        public HintsConfig hints;
        public float[] beatTargetsSec;
        public LogConfig log;
        public CheckConfig check;
        public static Balance Parse(string json) => JsonConvert.DeserializeObject<Balance>(json);
    }

    public sealed class CardConfig
    {
        public int pairCount, ghostCount, minHandAfterInitialPairs, maxRedeals;
        public Actor[] dealOrder, turnOrder;
        public Actor firstDrawer;
        public DrawFrom[] drawFrom;
        public BaitConfig bait;
        public float playerTimeLimitSec, endFlipSec, endReactionSec, endCollectSec;
        public DrawTiming[] timing;
        public DrawTiming playerTiming;
    }
    public sealed class DrawFrom { public Actor drawer, first, ifEmpty; }
    public sealed class BaitConfig { public Actor actor; public double chance; }      // 誰會被抬高的牌騙到、機率多少
    public sealed class DrawTiming { public Actor actor; public float turnShift, think, reach, hold, pull, quiet, place, total; }
    public sealed class RhythmConfig
    {
        public double bpm, hitWindowSec, inputLatencyOffsetSec, aromaBase, aromaMax;
        public int beatsPerPhrase, leadInBeats, easyAfterZeroHitRounds;
        public RhythmRound[] rounds;
        public int[] easyBeats;
        public int demoRounds; public double previewBeats; public float[] demoRetapSec = new float[0]; public float demoGiveUpSec;      // 第五版：前幾輪示範不計時；玩家的圈提早幾拍；示範時多久沒敲再敲一次、多久就往下
    }
    public sealed class RhythmRound { public int[] beats; }
    public sealed class HintsConfig { public float openSec, gentleSec, strangerPointSec, iconSec; public int[] gentleOnlyBeats = new int[0], softBeats = new int[0]; }
    public sealed class LogConfig { public float longPauseSec; }
    public sealed class CheckConfig { public int autoGames, watchdogDraws; public double loseRateMin, loseRateMax, baitLoseRateMin, baitLoseRateMax; public float leaveResponseSec; }
}
