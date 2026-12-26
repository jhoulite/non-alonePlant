using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Slice
{
    // 牌局教法（作者 2026-12-25「照這個教法做」「接著做教法」；提案：介面與操作 §9）：先看一次，再親手做一次。
    // 規則完全不動：牌在示範之後才發，玩家的對子在規則裡早就丟掉了，這裡只改「什麼時候演」。
    public sealed partial class SliceGame
    {
        readonly PressToDraw pairPress = new PressToDraw(); bool pairTaught; readonly HashSet<Actor> outOf = new HashSet<Actor>();

        // 陌生人用三張攤開的牌示範：一對丟到中間，只剩焦木 → 放下、點頭、另外兩人攤手（和結尾同一套）→ 收回、洗牌
        IEnumerator Lesson()
        {
            var e = F["lesson"]; CardStep = "demo"; var home = stage.Pile.position; var flat = Quaternion.Euler(90, F["ending"].F("turnDeg"), 0); var size = e["rowSize"].V3(); string pair = "card_large_" + PlayerHandView.Faces[(int)e["pairKind"]]; var row = e["row"].Select(p => home + p.V3()).ToArray(); var q = new Transform[3];
            foreach (var p in stage.Cast.Values) { Idle(p); p.Look = row[1]; } Stranger.Play(Move.Give); Side(Slide(stage.Deck, home + e["deckAside"].V3(), 0.4f));
            for (int i = 0; i < 3; i++) { int k = i; q[k] = stage.CardQuad("card_back"); loose.Add(q[k]); q[k].SetPositionAndRotation(stage.Deck.position + Vector3.up * 0.1f, Quaternion.Euler(90, 20, 0)); q[k].localScale = new Vector3(0.2f, 0.3f, 1); sound.Play("card_flip"); Side(Fly(q[k], () => row[k], flat, size, 0.5f, 0.25f, k < 2 ? pair : "card_large_joker")); yield return Wait(e.F("layEachSec")); }
            yield return Wait(e.F("lookSec")); Moment("拍5_示範_三張");
            var mid = (row[0] + row[1]) / 2; var half = stage.Cam.transform.right * size.x * 0.52f; Side(Slide(q[0], mid - half, e.F("togetherSec"))); yield return Slide(q[1], mid + half, e.F("togetherSec"));
            Stranger.Play(Move.Give); Side(PlayIn(0.26f, "card_pair")); yield return PairToPile(q[0], q[1], null); yield return Wait(0.3f);
            Stranger.Look = q[2].position; var hold = HandSpot(Stranger) - Vector3.up * 0.22f; yield return Fly(q[2], () => hold, stage.Cam.transform.rotation, CardSize(8, hold), e.F("pickSec"), 0.15f); yield return PutDown(Stranger, q[2], e.F("putDownSec"), "拍5_示範_放下焦木");
            // 三張都翻回牌背、收進牌堆，洗過再發
            foreach (Transform c in stage.Pile) loose.Add(c); stage.Pile.DetachChildren(); stage.ClearPile(); sound.Play("card_gather"); foreach (var p in stage.Cast.Values) { Idle(p); p.Look = home; } Side(Slide(stage.Deck, home, 0.35f)); foreach (var c in loose) Side(Fly(c, () => home + Vector3.up * 0.04f, Quaternion.Euler(90, 20, 0), new Vector3(0.2f, 0.3f, 1), 0.45f, 0.12f, "card_back")); Stranger.Play(Move.Give); yield return Wait(0.5f);
            foreach (var c in loose) Destroy(c.gameObject); loose.Clear(); yield return Tween(e.F("shuffleSec"), k => { stage.Deck.position = home + Vector3.up * 0.1f * Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2)); stage.Deck.rotation = Quaternion.Euler(0, 16 * Mathf.Sin(k * Mathf.PI * 4), 0); }); HomeDeck(); LessonSeen = true; CardStep = "";
        }
        void HomeDeck() => stage.Deck.SetPositionAndRotation(stage.Pile.position, Quaternion.identity);

        // 玩家看得到、還留在手上的那一對：靠在一起輕輕起伏，點其中一張就一起丟出去。點到別張只抬一下
        IEnumerator DiscardByHand(int kind)
        {
            pairTaught = true; CardStep = "pair"; hand.Gather(kind); hand.MyTurn = true; foreach (var f in stage.Fans.Values) f.Open = 0; foreach (var p in stage.Cast.Values) p.Look = p == Me ? stage.Pile.position : Me.HeadAt; pairPress.Reset(); var mouse = Input.Pos; Side(MomentIn(1.5f, "拍5_丟第一對"));
            Vector3 at(Vector2 v) => stage.Cam.ViewportToWorldPoint(new Vector3(v.x, v.y, 6.5f)); Vector3 first = default;      // 圖示淡出時牌已經不在手上，所以記住最後的位置
            yield return WaitPlayer("pair", () =>
            {
                first = at(hand.VisiblePoint(0)); if ((Input.Pos - mouse).sqrMagnitude > 1e-6f) { mouse = Input.Pos; pairPress.MouseMoved(); }
                int over = OverUi && !pairPress.Holding ? -1 : hand.HitTest(Input.Pos, pairPress.Holding ? F["raise"].F("marginH") : 0); if (Input.Arrow != 0) pairPress.Move(Input.Arrow, hand.Count); int take = pairPress.Step(over, Input.Pressed, Input.Released); if (Input.Action && !OverUi) take = pairPress.Keyed ? pairPress.Raised : 0;      // 按下抬起、放開才丟、滑開取消；空白鍵直接丟那一對
                hand.Cursor = pairPress.Holding || pairPress.Keyed ? pairPress.Raised : -1; if (Input.Pressed && over >= 0) sound.Play("card_touch"); if (take < 0) return false; if (hand.InPair(take)) return true; hand.Nudge(take); return false;
            }, new Hint { Own = true, PointAt = () => TargetPoint(Actor.Player), Icon = "g_point", IconAt = () => first }, F["lesson"].F("autoDiscardSec"));
            hand.Raised = hand.Cursor = -1; hand.MyTurn = false; hand.PairKind = -1; string face = "card_large_" + PlayerHandView.Faces[kind]; var a = TakeCard(Actor.Player, 0); var b = TakeCard(Actor.Player, 0); foreach (var c in new[] { a, b }) stage.SetCardFace(c, face);
            Side(PlayIn(0.26f, "card_pair")); yield return PairToPile(a, b, null); yield return Wait(0.45f); CardStep = "";
        }

        // 兩張一起飛到中間上方，再落到成對的牌堆
        IEnumerator PairToPile(Transform a, Transform b, string flipTo)
        {
            var rot = stage.Cam.transform.rotation; var size = CardSize(7, Above(0)()); Side(Fly(a, Above(-0.05f), rot, size, 0.42f, 0.12f, flipTo)); yield return Fly(b, Above(0.05f), rot, size, 0.42f, 0.12f, flipTo);
            yield return Wait(0.18f); foreach (var c in new[] { a, b }) { var s = stage.PileSpot(); loose.Remove(c); c.SetParent(stage.Pile, true); Side(Fly(c, () => s.pos, s.rot, new Vector3(0.2f, 0.3f, 1), 0.36f, 0.08f)); }
        }

        // 手空了是好事：攤開空手，再放鬆往後坐，看別人玩完
        void Outs() { if (cards.Over) return; foreach (var a in balance.card.turnOrder) if (cards.HandOf(a).Count == 0 && outOf.Add(a)) { stage.Cast[a].CardHand = -1; Side(LeanBack(stage.Cast[a])); } }
        IEnumerator LeanBack(Puppet p)
        {
            var l = F["lesson"]; Idle(p); p.Look = stage.Cast[CurrentDrawer].HeadAt; p.Lean = 0; OpenHands(p); yield return Wait(l.F("openHandsSec"));
            Moment("拍5_手空了"); p.Lean = l["backLean"].F(Stage.Key(p.Actor)); p.HandL = l["backL"].V3(); p.HandR = l["backR"].V3();
        }
    }
}
