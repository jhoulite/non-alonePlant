namespace Slice
{
    // 抽牌只按一下。滑鼠：滑過抬起，點一下就抽。觸控：按住抬起，放開抽。按住時滑開牌再放手就是取消。
    // 要在牌上按下才算數，所以輪到自己之前就按著的手指、從別處拖進來的都不會誤抽。
    public sealed class PressToDraw
    {
        bool down;
        public int Raised { get; private set; } = -1;
        // over：現在指著第幾張（-1＝沒有）。回傳要抽的那張，-1＝還沒
        public int Step(int over, bool pressed, bool released)
        {
            if (pressed) down = over >= 0; bool take = released && down && over >= 0; if (released) down = false; Raised = over; return take ? over : -1;
        }
        public void Cancel() => down = false;
    }
}
