using UnityEngine;
using UnityEngine.InputSystem;

namespace Slice
{
    // 只需要滑鼠左鍵。自動試玩把座標和按下寫進同一組欄位，所以走的是和玩家一樣的路。
    public sealed class SliceInput
    {
        public Vector2 Pos { get; private set; }                 // 畫面 0–1，左下起算
        public bool Pressed { get; private set; }
        public bool Released { get; private set; }
        public bool Held { get; private set; }
        public bool Action { get; private set; }                 // 空白鍵：主按鈕／敲鍋的捷徑
        public bool Cancel { get; private set; }                 // Esc
        public int GestureKey { get; private set; } = -1;        // 1–6：手勢捷徑
        public int Arrow { get; private set; }                   // ←／→：選牌
        public Camera View;                                       // 有黑邊時，滑鼠位置要換算到畫面範圍裡
        public bool Scripted; Vector2 nextPos; bool nextHeld, nextCancel, nextAction; int nextArrow;

        public void Script(Vector2 pos, bool held, bool cancel = false) { nextPos = pos; nextHeld = held; nextCancel = cancel; }
        public void ScriptKeys(int arrow, bool action) { nextArrow = arrow; nextAction = action; }
        public void Tick()
        {
            bool was = Held; Action = Cancel = false; GestureKey = -1; Arrow = 0;
            if (Scripted) { Pos = nextPos; Held = nextHeld; Cancel = nextCancel; Arrow = nextArrow; Action = nextAction; nextCancel = nextAction = false; nextArrow = 0; }
            else
            {
                var m = Mouse.current; if (m != null) { var p = m.position.ReadValue(); Pos = View == null ? new Vector2(p.x / Screen.width, p.y / Screen.height) : (Vector2)View.ScreenToViewportPoint(p); Held = m.leftButton.isPressed; }
                var k = Keyboard.current; if (k != null) { Action = k.spaceKey.wasPressedThisFrame; Cancel = k.escapeKey.wasPressedThisFrame; Arrow = k.leftArrowKey.wasPressedThisFrame ? -1 : k.rightArrowKey.wasPressedThisFrame ? 1 : 0; var d = new[] { k.digit1Key, k.digit2Key, k.digit3Key, k.digit4Key, k.digit5Key, k.digit6Key }; for (int i = 0; i < 6; i++) if (d[i].wasPressedThisFrame) GestureKey = i; }
            }
            Pressed = Held && !was; Released = !Held && was;
        }
        public void Consume() { Pressed = Released = Action = false; GestureKey = -1; }
    }
}
