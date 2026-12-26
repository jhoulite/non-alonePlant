using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Slice
{
    // 第五版（作者 2026-12-26「四項一起開工」）：看得出誰抽誰的弧線和亮邊、被抽之前可以抬高一張牌（UIUX §10-3、§10-4）。
    // 這裡的演出只看「誰抽誰」「第幾張」和時間，不讀牌的內容。
    public sealed partial class SliceGame
    {
        readonly HandRaise raise = new HandRaise(); readonly System.Random showRng = new System.Random(); DrawArc arc; bool raising, swelled; double liftedAt = -9; int waves; bool raiseShown;
        public HandRaise Raise => raise; public DrawArc Arc => arc; public bool RaiseSeen { get; private set; }      // RaiseSeen：玩家抬過一次就不再提示，和示範一樣只記到程式關閉
        public void ForgetRaiseHints() { RaiseSeen = raiseShown = false; waves = 0; }                                  // 檢查用：當作剛開程式
        public bool CanRaise => raising && cards != null && !cards.Over && CurrentDrawer != Actor.Player && openFan == null && CardStep != "pair" && hand.Visible && hand.Count > 0;

        // 紀錄用：這一次抽牌之前，玩家抬了哪張、換過幾次、是不是那張被拿走
        int rowRaised = -1, rowRaisedCard = -1, rowSwaps, rowCancels; bool rowTaken; void ClearRow() { rowRaised = rowRaisedCard = -1; rowSwaps = rowCancels = 0; rowTaken = false; }

        void LiftSound() { if (SliceClock.Now - liftedAt < F["raise"].F("soundGapSec")) return; liftedAt = SliceClock.Now; sound.Play("card_lift"); }
        // 輪到別人的時候，玩家可以點自己的牌：抬起、放下、換一張。抬哪張都是同一個聲音
        void StepHand()
        {
            if (!CanRaise) { if (hand.Lifted >= 0 || CardStep != "pair") hand.Lifted = -1; if (CardStep != "pair") hand.Cursor = -1; return; }
            int over = OverUi && !raise.Holding ? -1 : hand.HitTest(Input.Pos, raise.Holding ? F["raise"].F("marginH") : 0); var did = raise.Step(over, hand.Count, Input.Pressed, Input.Released); int at = over;
            if (Input.Arrow != 0) raise.Move(Input.Arrow, hand.Count); if (Input.Action && !OverUi) { at = raise.Cursor; did = raise.Toggle(hand.Count); }
            if (did == HandTap.Raised) { LiftSound(); RaiseSeen = true; } else if (did == HandTap.Refused) hand.Nudge(at);
            hand.Lifted = raise.Raised; hand.Cursor = raise.Pressing >= 0 ? raise.Pressing : raise.Cursor;
        }

        Vector2 InH(Vector2 view) => new Vector2(view.x * 100 * ui.Aspect, view.y * 100);
        Rect CardsBox(Actor a) { if (a == Actor.Player) return new Rect(InH(hand.TopCenter(F["drawArc"].F("aboveHandH"))), Vector2.zero); var f = stage.Fans[a]; var b = f.Box; b.position += InH(stage.Rig.View(f.Center)); return b; }
        Vector2 CardsEnd(Actor a, Actor other) => DrawArc.Leave(CardsBox(a), CardsBox(other).center);
        public Actor? TurnTarget { get; private set; }
        void Edges(Actor? from) { foreach (var kv in stage.Fans) { kv.Value.Edge = kv.Key == from; if (kv.Key != from) kv.Value.EdgeWide = false; } hand.Edge = from == Actor.Player; }
        void ShowTurn(Actor drawer, Actor from) { TurnTarget = from; arc.Show(() => CardsEnd(from, drawer), () => CardsEnd(drawer, from)); Edges(from); }
        void HideTurn() { arc?.Hide(); if (hand != null) Edges(null); }
        void StopRaise() { raising = false; liftedAt = -9; raise.Reset(); ClearRow(); HideTurn(); }

        // 牌沿著弧線飛；沒參與的第三個人視線跟著牌。誰抽誰、抽到什麼都一樣
        IEnumerator FlyArc(Transform q, Actor drawer, Actor from, Vector3 size, float sec)
        {
            var p0 = q.position; var r0 = q.rotation; var s0 = q.localScale; var rot = stage.Cam.transform.rotation; var to = stage.Cast[drawer];
            yield return Tween(sec, k =>
            {
                var at = Vector3.Lerp(p0, HandSpot(to), k); q.position = at + stage.Cam.transform.up * (arc.Bow * CardSize(1, at).x * 4 * k * (1 - k)); q.rotation = Quaternion.Slerp(r0, rot, k); q.localScale = Vector3.Lerp(s0, size, k);
                foreach (var p in stage.Cast.Values) if (p.Actor != drawer && p.Actor != from) p.Look = p.Actor == Actor.Player ? Vector3.Lerp(to.HeadAt, q.position, 0.5f) : q.position;      // 玩家的帽子大，只轉一半，才不會蓋到爺爺的腳
            });
        }

        // 每次開程式的第一局，陌生人第一次抽爺爺時，爺爺慢慢抬高自己的一張。抬哪張用另一組亂數，和牌的內容無關；陌生人照常隨機抽
        void MaybeGrandpaShows(Actor who, Actor from) { if (raiseShown || who != Actor.Stranger || from != Actor.Grandpa || stage.Fans[from].Count < 2) return; raiseShown = true; stage.Fans[from].Lifted = showRng.Next(stage.Fans[from].Count); LiftSound(); Side(MomentIn(1.2f, "拍5_爺爺示範抬牌")); }
        // 接著爺爺抽玩家時，玩家的手牌從左到右各抬一下。抬過就不再提示，最多兩次
        void MaybeWave(Actor who, Actor from) { if (RaiseSeen || waves >= F["raise"].F("waveTimes") || who != Actor.Grandpa || from != Actor.Player || raise.Raised >= 0) return; waves++; hand.Wave(); }
        // 每局第一次輪到玩家抽：約 2 秒後對方整排牌一起起伏一次，不指向某一張
        IEnumerator SwellOnce(CardFan fan)
        {
            var c = F["raise"]; yield return Wait(c.F("swellAtSec")); if (openFan != fan || selected >= 0) yield break; if (Motion.Reduce) { fan.EdgeWide = true; yield return Wait(c.F("swellSec")); fan.EdgeWide = false; yield break; }
            for (float k = 0; k < 1 && openFan == fan && selected < 0; k += dt / c.F("swellSec")) { fan.Rise = c.F("swellH") * Mathf.Sin(k * Mathf.PI); yield return null; } fan.Rise = 0;
        }
    }
}
