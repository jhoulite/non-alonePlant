using System.Collections.Generic;

namespace Slice
{
    public readonly struct TurnStep
    {
        public readonly string Name, Action, Sound; public readonly float Start, Duration;      // Sound 在這一段開始時播
        public TurnStep(string name, string action, string sound, float start, float duration) { Name = name; Action = action; Sound = sound; Start = start; Duration = duration; }
    }

    // 一次抽牌的演出。只有最後的「放牌」看得到成不成對，而且只收 ShowEvent，不知道是哪張牌。
    public static class TurnScript
    {
        public static List<TurnStep> BeforePlace(DrawTiming t)
        {
            var steps = new List<TurnStep>(); float at = 0;
            void Add(string name, string action, string sound, float sec) { if (sec <= 0) return; steps.Add(new TurnStep(name, action, sound, at, sec)); at += sec; }
            Add("turnShift", "lean", "", t.turnShift); Add("think", "look", "", t.think); Add("reach", "reach", "", t.reach); Add("hold", "hold", "card_touch", t.hold); Add("pull", "pull", "card_pull", t.pull); Add("quiet", "still", "", t.quiet);
            return steps;
        }
        public static TurnStep Place(DrawTiming t, ShowEvent e) => new TurnStep("place", e.Matched ? "pair" : "tuck", e.Matched ? "card_pair" : "card_tuck", t.turnShift + t.think + t.reach + t.hold + t.pull + t.quiet, t.place);
    }
}
