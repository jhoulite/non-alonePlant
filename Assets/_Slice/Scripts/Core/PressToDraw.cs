using System;

namespace Slice
{
    // 抽牌只按一下。滑鼠：滑過抬起，點一下就抽。觸控：按住抬起，放開抽。按住時滑開牌再放手就是取消。鍵盤：方向鍵選、空白鍵抽。
    // 要在牌上按下才算數，所以輪到自己之前就按著的手指、從別處拖進來的都不會誤抽。
    public sealed class PressToDraw
    {
        bool down; int key = -1;
        public int Raised { get; private set; } = -1;
        public int Cancels { get; private set; }
        public bool Holding => down; public bool Keyed => key >= 0;
        // over：現在指著第幾張（-1＝沒有）。回傳要抽的那張，-1＝還沒
        public int Step(int over, bool pressed, bool released)
        {
            if (pressed) { down = over >= 0; key = -1; } bool mine = released && down; if (released) down = false; if (mine && over < 0) Cancels++; Raised = key >= 0 ? key : over; return mine ? over : -1;
        }
        public void Move(int dir, int count) { if (count > 0) { key = Raised < 0 ? count / 2 : Math.Max(0, Math.Min(count - 1, Raised + dir)); Raised = key; } }      // 第一次按從中間那張開始
        public void MouseMoved() => key = -1;
        public int Confirm() => Raised;
        public void Cancel() { if (down) Cancels++; down = false; key = Raised = -1; }
        public void Reset() { down = false; key = Raised = -1; Cancels = 0; }
    }
}
