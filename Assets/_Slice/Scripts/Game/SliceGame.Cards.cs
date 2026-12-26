using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Slice
{
    // 拍 5：三人抽鬼牌。這裡知道每張牌是什麼，但交給演出（角色、牌扇、聲音）的只有 ShowEvent 和張數。
    public sealed partial class SliceGame
    {
        CardGame cards; CardFan openFan; int selected = -1; readonly List<Transform> loose = new List<Transform>(); public CardGame Cards => cards; public string CardStep { get; private set; } = ""; public bool GhostShown { get; private set; } public bool LessonSeen { get; set; }      // LessonSeen：示範播完才算看過，只記到程式關閉

        void LogShow(ShowEvent e) => logs.cardShow.Add(new SliceLogs.ShowRow { time = SliceClock.Now, type = e.Type.ToString().ToLowerInvariant(), drawer = e.Type == ShowType.Draw ? Stage.Key(e.Drawer) : null, target = e.Type == ShowType.Draw ? Stage.Key(e.Target) : null, loser = e.Type == ShowType.End ? Stage.Key(e.Loser) : null, matched = e.Matched, pairKind = e.PairKind });
        void LogStep(Actor who, TurnStep s, bool quiet = false) { CardStep = s.Name; logs.cardShow.Add(new SliceLogs.ShowRow { time = SliceClock.Now, type = "step", drawer = Stage.Key(who), step = s.Name, action = s.Action, sound = s.Sound }); if (quiet) return; if (s.Sound == "card_pair") Side(PlayIn(0.26f, s.Sound)); else if (s.Sound != "") sound.Play(s.Sound); }      // 兩張牌飛到一起才響；離開時和其他旁支一起取消

        IEnumerator CardTable()
        {
            cards = null; pairTaught = swelled = false; StopRaise(); outOf.Clear(); HomeDeck(); stage.BowlPlayer.gameObject.SetActive(false); stage.BowlStranger.gameObject.SetActive(false); stage.Tomato.gameObject.SetActive(false); stage.Chili.gameObject.SetActive(false); TidyLogs(); if ((stage.Pot.position - stage.Layout["scene"]["pot"].V3()).magnitude > 0.1f) yield return PlacePot("aside"); stage.Steam.Rate = 2;
            Stranger.Look = stage.Deck.position; Stranger.Play(Move.Give); yield return Wait(0.5f); stage.Deck.gameObject.SetActive(true); sound.Play("card_gather"); yield return Wait(0.9f); Stranger.Look = Me.HeadAt; Me.Look = Stranger.HeadAt; Stranger.Play(Move.Ask); Bubble(Stranger, "card_back", 3);
            AddSpot("deck", stage.Deck, 8, 0.08f); ui.Show("main", true, "g_nod"); Side(MomentIn(0.6f, "拍5_邀請")); yield return WaitPlayer("deck", () => Main || Clicked("deck") || gesture == "nod", new Hint { Bobs = new[] { stage.Deck }, PointAt = () => stage.Deck.position + Vector3.up * 0.1f, Icon = "g_nod" }, B("strangerTakesOverSec"));
            DropSpots(); ui.Show("main", false); if (gaveUp) { Stranger.Look = stage.Deck.position; Stranger.Play(Move.Give); yield return Wait(0.3f); PackCards(); yield return Wait(2); Idle(Stranger); flow.Complete(); yield break; }      // 沒回應就把牌收起來，不再問
            if (gesture != "nod") { Me.Play(Move.Nod); Bubble(Me, "g_nod"); } yield return Wait(0.8f);
            // 爺爺睜開眼，慢吞吞挪過來，伸手要牌
            Grandpa.EyesClosed = false; Grandpa.Look = stage.Deck.position; yield return Wait(0.8f); var g0 = Grandpa.Root.position; var r0 = Grandpa.Root.rotation; var to = stage.SeatLook(Actor.Grandpa) - stage.Seat(Actor.Grandpa); to.y = 0; for (int i = 0; i < 3; i++) { float a = i / 3f, b = (i + 1) / 3f; yield return Tween(0.6f, k => { float t = Mathf.Lerp(a, b, k); Grandpa.Root.position = Vector3.Lerp(g0, stage.Seat(Actor.Grandpa), t) + Vector3.up * 0.05f * Mathf.Sin(k * Mathf.PI); Grandpa.Root.rotation = Quaternion.Slerp(r0, Quaternion.LookRotation(to), t); }); sound.Play("footstep"); yield return Wait(0.18f); } Grandpa.LegReach = F["turnPose"].F("grandpaLegReach"); Grandpa.Play(Move.Give); yield return Wait(0.9f);

            if (!LessonSeen) yield return Lesson();
            cards = CardGame.Deal(balance.card, rng); logs.redeals = cards.Redeals; HoldCards(Stranger); HoldCards(Grandpa); hand.Visible = true; hand.MyTurn = false; yield return DealOut(); stage.Deck.gameObject.SetActive(false); yield return DiscardPairs(); raising = true;
            while (cards.BeginTurn(out var drawer, out var target))
            {
                PoseTurn(drawer, target); if (drawer == Actor.Player) yield return MyTurn(target); else yield return BotTurn(drawer, target);
                foreach (var a in new[] { Actor.Stranger, Actor.Grandpa }) if (cards.HandOf(a).Count == 0) stage.Cast[a].CardHand = -1; if (cards.HandOf(Actor.Player).Count == 0 && logs.playerOutAt < 0) logs.playerOutAt = SliceClock.Now; Outs();
            }
            StopRaise(); yield return FinishGame(); flow.Complete();
        }

        Vector3 ReachPoint(Puppet p, Actor target, float len) { var from = new Vector3(0, 0.42f, 0); var to = p.Root.InverseTransformPoint(TargetPoint(target)); to.y = p.Actor == Actor.Player ? to.y : (float)F["turnPose"]["reachY"][Stage.Key(p.Actor)]; return from + (to - from).normalized * len; }      // 手往下、往外伸，不貼著臉
        enum HoldAt { Rest, Draw, Offer, Low }      // 遞出去給人抽、不關自己的事就收低（UIUX §10-3）
        void HoldCards(Puppet p, HoldAt how = HoldAt.Rest) { var pose = stage.Layout["scene"]["poses"]["player"][Stage.Key(p.Actor)]; p.CardHand = (string)pose["holdHand"] == "R" ? 1 : 0; var turn = F["turnPose"]["hold"][Stage.Key(p.Actor)]; var at = how == HoldAt.Draw && turn != null ? turn.V3() : pose["hold"].V3(); var more = F["turnPose"]; if (how == HoldAt.Offer) at += new Vector3(0, more.F("offerUpM"), more.F("offerForwardM")); if (how == HoldAt.Low) at.y -= more.F("lowDownM"); if (p.CardHand == 1) p.HandR = at; else p.HandL = at; }
        // 輪到誰：那個人前傾、空著的手伸向要抽的人；另外兩人幾乎坐直，只把頭轉過去。三個人都用同一套
        void PoseTurn(Actor drawer, Actor target, bool offer = true)
        {
            CurrentDrawer = drawer; var t = F["turnPose"]; foreach (var p in stage.Cast.Values)
            {
                bool on = p.Actor == drawer; if (outOf.Contains(p.Actor)) { p.Look = stage.Cast[drawer].HeadAt; continue; } p.Lean = on ? (float)t["lean"][Stage.Key(p.Actor)] : offer && p.Actor == target ? t.F("offerLean") : (float)t["othersLean"]; p.Roll = 0; var aim = TargetPoint(target); var local = p.Root.InverseTransformPoint(aim); p.Yaw = on ? Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -1, 1) * (float)t["yaw"] : 0;
                p.Look = on ? p.Actor == Actor.Player ? offer ? aim : p.Look : offer ? stage.Cast[target].HeadAt : aim : stage.Cast[drawer].HeadAt; int free = p.CardHand == 0 ? 1 : p.CardHand == 1 ? 0 : local.x < 0 ? 0 : 1; Vector3? rest = p.Actor == Actor.Player ? (Vector3?)null : new Vector3(free == 1 ? 0.2f : -0.2f, 0.2f, 0.36f), reach = on ? ReachPoint(p, target, 0.62f) : rest;
                if (free == 1) p.HandR = reach; else p.HandL = reach; if (p.Actor == Actor.Player && !on) Idle(p); if (p.Actor == Actor.Player && !on) { p.Lean = 2; p.Look = stage.Cast[drawer].HeadAt; }
            }
            if (stage.Fans.ContainsKey(drawer) && cards != null && cards.HandOf(drawer).Count > 0) HoldCards(stage.Cast[drawer], HoldAt.Draw); foreach (var a in stage.Fans.Keys) if (a != drawer && stage.Cast[a].CardHand >= 0) HoldCards(stage.Cast[a], !offer ? HoldAt.Rest : a == target ? HoldAt.Offer : HoldAt.Low);
            foreach (var kv in stage.Fans) kv.Value.Open = kv.Key == target ? drawer == Actor.Player ? 1 : 0.3f : 0; hand.MyTurn = drawer == Actor.Player;      // 被抽時只抬被抽的那張，整排升起只代表輪到你
        }
        Vector3 TargetPoint(Actor a) => a == Actor.Player ? Me.Root.TransformPoint(new Vector3(-0.1f, 0.45f, 0.4f)) : stage.Fans[a].Count > 0 ? stage.Fans[a].Center : stage.Cast[a].HeadAt;

        IEnumerator BotTurn(Actor who, Actor from)
        {
            var timing = balance.card.timing.First(t => t.actor == who); var me = stage.Cast[who]; int pick = -1; Transform fly = null; ClearRow(); ShowTurn(who, from);
            foreach (var s in TurnScript.BeforePlace(timing))
            {
                if (s.Action == "reach" && from == Actor.Player)      // 手要伸出去的那一刻鎖定。手指還按著就等放開，最多多等 2 秒；這時人停在「想」的姿勢
                {
                    for (float more = 0; raise.Holding && more < F["raise"].F("holdWaitSec"); more += dt) yield return null; raise.Lock();
                }
                LogStep(who, s); double end = SliceClock.Now + s.Duration;
                if (s.Action == "look") { me.Look = TargetPoint(from); MaybeGrandpaShows(who, from); MaybeWave(who, from); }
                if (s.Action == "reach") { bool mine = from == Actor.Player; pick = cards.BotPick(mine ? raise.Raised : -1); if (mine && raise.Raised >= 0) { rowRaised = raise.Raised; rowRaisedCard = hand.CardAt(rowRaised); rowTaken = pick == rowRaised; } if (mine) rowSwaps = raise.Swaps; ReachFor(me, from); }
                if (s.Action == "hold") { if (from == Actor.Player) hand.Raised = pick; else stage.Fans[from].Raised = pick; yield return Wait(0.35f); Moment((who == Actor.Stranger ? "拍5_陌生人抽" : "拍5_爺爺抽") + (from == Actor.Player ? "玩家" : from == Actor.Grandpa ? "爺爺" : "陌生人")); }
                if (s.Action == "pull") { fly = TakeCard(from, pick); if (from == Actor.Player) { raise.Reset(); raise.Lock(); hand.Lifted = -1; } else stage.Fans[from].Lifted = -1; cards.Draw(pick); HideTurn(); PoseTurn(who, from, false); yield return FlyArc(fly, who, from, CardSize(4, HandSpot(me)), s.Duration * 0.95f); PoseTurn(who, from, false); }
                while (SliceClock.Now < end) { if (fly != null) fly.position = HandSpot(me); yield return null; }
            }
            yield return PlaceCard(who, timing, fly); if (from == Actor.Player) raise.Reset();      // 別人互抽時先抬好的，留到自己被抽
        }
        void ReachFor(Puppet p, Actor from) { p.Follow = 3.2f; p.Lean += 4; p.Yaw += (p.CardHand == 1 ? 1 : -1) * (float)F["turnPose"]["reachTwist"];      // 伸出去的那邊肩膀往前轉
            var r = ReachPoint(p, from, 0.85f); if (p.CardHand == 1) p.HandL = r; else p.HandR = r; }
        Vector3 HandSpot(Puppet p) => p.Actor == Actor.Player ? stage.Cam.ViewportToWorldPoint(new Vector3(0.5f, 0.1f, 6.5f)) : p.CardHand >= 0 && stage.Fans[p.Actor].Count > 0 ? stage.Fans[p.Actor].Center + stage.Cam.transform.up * 0.02f - stage.Cam.transform.forward * 0.08f : p.HeadAt - Vector3.up * 0.3f - stage.Cam.transform.forward * 0.5f;
        Vector3 CardSize(float widthH, Vector3 at) { float m = 2f * Vector3.Dot(at - stage.Cam.transform.position, stage.Cam.transform.forward) * Mathf.Tan(stage.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 100f; return new Vector3(widthH * m, widthH * 1.5f * m, 1); }

        // 從某人手上拿走一張，畫面上一律是牌背
        Transform TakeCard(Actor from, int i)
        {
            var q = stage.CardQuad("card_back"); loose.Add(q);
            if (from == Actor.Player) { var v = hand.ViewPos(i); q.SetPositionAndRotation(stage.Cam.ViewportToWorldPoint(new Vector3(v.x, v.y, 6.5f)), stage.Cam.transform.rotation); q.localScale = CardSize(9, q.position); hand.RemoveAt(i); }
            else { var c = stage.Fans[from].Card(i); q.SetPositionAndRotation(c.position, c.rotation); q.localScale = c.lossyScale; stage.Fans[from].RemoveAt(i); }
            return q;
        }
        IEnumerator Fly(Transform q, Func<Vector3> to, Quaternion rot, Vector3 size, float sec, float arc, string flipTo = null)
        {
            var p0 = q.position; var r0 = q.rotation; var s0 = q.localScale; bool flipped = flipTo == null;
            yield return Tween(sec, k => { q.position = Vector3.Lerp(p0, to(), k) + Vector3.up * arc * Mathf.Sin(k * Mathf.PI); q.rotation = Quaternion.Slerp(r0, rot, k); var s = Vector3.Lerp(s0, size, k); if (flipTo != null) s.x *= Mathf.Max(0.04f, Mathf.Abs(Mathf.Cos(Mathf.Min(k * 2, 1) * Mathf.PI))); if (!flipped && k >= 0.25f) { flipped = true; stage.SetCardFace(q, flipTo); } q.localScale = s; });
        }

        // 放牌：到這一刻才知道成不成對。沒成對和抽到鬼走完全一樣的路
        IEnumerator PlaceCard(Actor who, DrawTiming timing, Transform fly)
        {
            var e = cards.Place(); LogShow(e); var step = TurnScript.Place(timing, e); bool teach = who == Actor.Player && e.Matched && !pairTaught; LogStep(who, step, teach); double end = SliceClock.Now + step.Duration; var r = cards.Records[cards.Records.Count - 1]; logs.draws.Add(new SliceLogs.DrawRow { drawer = Stage.Key(r.Drawer), target = Stage.Key(r.Target), card = r.Card, matched = r.Matched, thinkSec = who == Actor.Player ? thinkSec : -1, drawCancels = rowCancels, raised = rowRaised, raisedCard = rowRaisedCard, raiseSwaps = rowSwaps, raisedTaken = rowTaken }); ClearRow(); var p = stage.Cast[who];
            if (e.Matched)
            {
                if (teach) { loose.Remove(fly); Destroy(fly.gameObject); hand.Add(r.Card); yield return Wait(0.5f); yield return DiscardByHand(e.PairKind); }      // 玩家第一次湊成對：先看到兩張在手上，自己丟
                else { var mate = TakeCard(who, who == Actor.Player ? hand.IndexOfKind(e.PairKind) : stage.Fans[who].Count / 2); yield return PairToPile(mate, fly, "card_large_" + PlayerHandView.Faces[e.PairKind]); }
            }
            else { if (who == Actor.Player) hand.Add(cards.HandOf(who).Last()); else stage.Fans[who].SetCount(cards.HandOf(who).Count); loose.Remove(fly); Destroy(fly.gameObject); }
            while (SliceClock.Now < end) yield return null; p.Follow = 5; CardStep = "";
        }
        Func<Vector3> Above(float dx) => () => stage.Pile.position + Vector3.up * 0.42f + stage.Cam.transform.right * dx * 2.4f;

        // 玩家：滑過抬起，按一下就抽（PressToDraw）。不限時
        float thinkSec; readonly PressToDraw drawPress = new PressToDraw();
        IEnumerator MyTurn(Actor from)
        {
            var t = balance.card.playerTiming; ClearRow(); raise.Reset(); ShowTurn(Actor.Player, from); LogStep(Actor.Player, new TurnStep("turnShift", "lean", "", 0, t.turnShift)); yield return Wait(t.turnShift); CardStep = "think"; var fan = openFan = stage.Fans[from]; selected = -1; drawPress.Reset(); double start = SliceClock.Now; int take = -1; float seen = 0, upFor = 0, margin = F["raise"].F("marginH"); var owner = stage.Cast[from]; var mouse = Input.Pos; if (!swelled) { swelled = true; Side(SwellOnce(fan)); }
            yield return WaitPlayer("draw", () =>
            {
                if ((Input.Pos - mouse).sqrMagnitude > 1e-6f) { mouse = Input.Pos; drawPress.MouseMoved(); } int over = OverUi && !drawPress.Holding ? -1 : fan.HitTest(stage.Cam, Input.Pos, drawPress.Holding ? margin : 0);
                if (Input.Arrow != 0) drawPress.Move(Input.Arrow, fan.Count); take = drawPress.Step(over, Input.Pressed, Input.Released); if (Input.Action && !OverUi) take = drawPress.Confirm(); if (Input.Pressed && over >= 0) sound.Play("card_touch");
                upFor += dt; if (drawPress.Raised != selected) { upFor = 0; fan.Rise = 0; if (drawPress.Raised >= 0) { cardHints.Touch(); fan.Bob = false; LiftSound(); } }      // 正在挑牌，不算發呆
                fan.Raised = selected = drawPress.Raised; if (selected >= 0 && fan.Count >= 2) { seen += dt; if (seen > 0.4f) Moment("拍5_輪到玩家"); } return take >= 0;
            }, new Hint { Fan = fan, PointAt = () => fan.Center, Who = owner, Icon = "g_point", IconAt = () => fan.Center });
            thinkSec = (float)(SliceClock.Now - start); rowCancels = drawPress.Cancels; int i = Mathf.Clamp(take, 0, fan.Count - 1); openFan = null; fan.Rise = 0; fan.EdgeWide = false; fan.Raised = i; for (; upFor < F["raise"].F("quickLiftSec"); upFor += dt) yield return null;      // 點得很快時也先抬起，看得出抽了哪張
            selected = -1; CardStep = "pull"; sound.Play("card_pull"); var fly = TakeCard(from, i); cards.Draw(i); HideTurn(); PoseTurn(Actor.Player, from, false); yield return FlyArc(fly, Actor.Player, from, CardSize(9, HandSpot(Me)), t.pull); PoseTurn(Actor.Player, from, false); CardStep = "quiet"; yield return Wait(t.quiet); yield return PlaceCard(Actor.Player, t, fly);
        }

        IEnumerator DealOut()
        {
            var order = balance.card.dealOrder; int total = balance.card.pairCount * 2 + balance.card.ghostCount; float each = B("dealSec") / total; var kept = order.ToDictionary(a => a, a => cards.HandOf(a).Count);
            for (int i = 0; i < total; i++) { var a = order[i % order.Length]; var q = stage.CardQuad("card_back"); loose.Add(q); q.SetPositionAndRotation(stage.Deck.position + Vector3.up * 0.1f, Quaternion.Euler(90, 20, 0)); q.localScale = new Vector3(0.2f, 0.3f, 1); Side(DealOne(q, a)); if (i % 4 == 0) sound.Play("card_pull"); yield return Wait(each); }
            yield return Wait(0.5f);
        }
        IEnumerator DealOne(Transform q, Actor a) { var p = stage.Cast[a]; yield return Fly(q, () => HandSpot(p), stage.Cam.transform.rotation, CardSize(4, HandSpot(p)), 0.35f, 0.2f); loose.Remove(q); Destroy(q.gameObject); if (a != Actor.Player) stage.Fans[a].SetCount(stage.Fans[a].Count + 1); }
        // 開局各自把成對的牌丟到中間。這些對子本來就公開。玩家的那一對自己丟，丟完才開始抽
        IEnumerator DiscardPairs()
        {
            var show = cards.HandOf(Actor.Player).ToList(); var mine = cards.InitialPairs(Actor.Player); foreach (int kind in mine) { show.Insert(1, 2 * kind + 1); show.Add(2 * kind + 2); } hand.Set(show);      // 玩家開局最多一對（再多就會重發），先留在手上給玩家看
            foreach (var a in balance.card.turnOrder)
            {
                if (a == Actor.Player) continue; var pairs = cards.InitialPairs(a); if (pairs.Count == 0) continue; sound.Play("card_pair"); var p = stage.Cast[a];
                foreach (int kind in pairs) for (int n = 0; n < 2; n++) { var q = stage.CardQuad("card_back"); q.SetParent(stage.Pile, true); q.SetPositionAndRotation(HandSpot(p), stage.Cam.transform.rotation); q.localScale = CardSize(4, q.position); var s = stage.PileSpot(); Side(Fly(q, () => s.pos, s.rot, new Vector3(0.2f, 0.3f, 1), 0.5f, 0.25f, "card_large_" + PlayerHandView.Faces[kind])); }
                stage.Fans[a].SetCount(cards.HandOf(a).Count); yield return Wait(0.8f);
            }
            foreach (int kind in mine) yield return DiscardByHand(kind);
        }

        // 翻牌 2 秒 → 三人反應 5 秒 → 一起收牌 3 秒。反應段（作者 2026-12-25「用這個動作」「照這兩點改」「不要苦笑」）：輸的人把焦木放在自己面前、停約 2 秒、點頭，另外兩人攤開空手，焦木再放到中間。誰輸都一樣
        IEnumerator FinishGame()
        {
            var c = balance.card; var e = cards.End(); LogShow(e); logs.loser = Stage.Key(e.Loser); logs.cardsEndedAt = SliceClock.Now; CardStep = "flip"; foreach (var f in stage.Fans.Values) f.Open = 0; hand.MyTurn = false; var loser = stage.Cast[e.Loser]; foreach (var p in stage.Cast.Values) { int h = p.CardHand; Idle(p); p.CardHand = h; if (h >= 0) HoldCards(p); p.Lean = 4; p.Look = loser.HeadAt; }
            var held = HandSpot(loser) - stage.Cam.transform.forward * 1.3f; if (e.Loser == Actor.Player) held = stage.Cam.ViewportToWorldPoint(new Vector3(0.5f, 0.24f, 6.5f)); Func<Vector3> show = () => held; var q = TakeCard(e.Loser, 0); sound.Play("card_flip"); GhostShown = true; yield return Fly(q, show, stage.Cam.transform.rotation, CardSize(11, held), 0.8f, 0.15f, "card_large_joker"); Moment("拍5_翻牌"); yield return Wait(c.endFlipSec - 0.8f);
            CardStep = "reaction"; yield return PutDown(loser, q, c.endReactionSec, "拍5_放下焦木");
            CardStep = "collect"; PackCards(); foreach (var p in stage.Cast.Values) { p.Look = stage.Pile.position; if (p != Grandpa) p.Play(Move.Give); } yield return Wait(c.endCollectSec); foreach (var p in stage.Cast.Values) Idle(p); CardStep = "";
        }

        void OpenHands(Puppet p) { var o = F["ending"]["open"][Stage.Key(p.Actor)]; p.HandL = o["L"].V3(); p.HandR = o["R"].V3(); }
        // 放下焦木這一套，發牌前的示範和結尾共用。點頭前先抬頭看人，才不像垮下去
        IEnumerator PutDown(Puppet who, Transform q, float total, string moment)
        {
            var e = F["ending"]; float place = e.F("placeSec"), stay = e.F("staySec"), center = e.F("toCenterSec"); var flat = Quaternion.Euler(90, e.F("turnDeg"), 0); var others = stage.Cast.Values.Where(p => p != who).ToArray(); var front = who.Root.TransformPoint(e["front"][Stage.Key(who.Actor)].V3());
            foreach (var p in stage.Cast.Values) { Idle(p); p.Look = front; } who.Play(Move.Give); yield return Fly(q, () => front, flat, e["frontSize"].V3(), place, 0.1f);
            foreach (var p in others) { OpenHands(p); p.Look = who.HeadAt; } yield return Wait(e.F("lookUpAtSec")); who.Look = (who == Me ? Stranger : Me).HeadAt; yield return Wait(e.F("nodAtSec") - e.F("lookUpAtSec")); who.Play(Move.Nod); yield return Wait(0.5f); Moment(moment); yield return Wait(stay - e.F("nodAtSec") - 0.5f);
            var mid = stage.Pile.position + e["besidePile"].V3(); who.Look = mid; who.Play(Move.Give); yield return Fly(q, () => mid, flat, e["pileSize"].V3(), center, 0.12f); foreach (var p in stage.Cast.Values) p.Look = mid; yield return Wait(total - place - stay - center);
        }

        // 收牌：場上所有的牌都以牌背朝上收到中間，然後收走。中途離開也走這裡，不會翻出任何一張
        void PackCards()
        {
            openFan = null; ui.Show("main", false); hand.Visible = false; hand.MyTurn = false; hand.PairKind = -1; HomeDeck(); outOf.Clear(); bool any = false; CardStep = "";
            foreach (var f in stage.Fans.Values) { any |= f.Count > 0; for (int i = 0; i < f.Count; i++) { var c = f.Card(i); var q = stage.CardQuad("card_back"); q.SetPositionAndRotation(c.position, c.rotation); q.localScale = c.lossyScale; loose.Add(q); } f.SetCount(0); f.Open = 0; }
            foreach (Transform c in stage.Pile) { loose.Add(c); any = true; } stage.Pile.DetachChildren(); foreach (var p in stage.Cast.Values) p.CardHand = -1; if (hand.Count > 0) { any = true; for (int i = 0; i < hand.Count; i++) { var v = hand.ViewPos(i); var q = stage.CardQuad("card_back"); q.SetPositionAndRotation(stage.Cam.ViewportToWorldPoint(new Vector3(v.x, v.y, 6.5f)), stage.Cam.transform.rotation); q.localScale = CardSize(9, q.position); loose.Add(q); } hand.Set(new int[0]); }
            foreach (var q in loose) stage.SetCardFace(q, "card_back"); if (stage.Deck.gameObject.activeSelf) { any = true; } if (!any) return; sound.Play("card_gather"); Side(GatherAway(loose.ToArray())); loose.Clear(); cards = null;
        }
        IEnumerator GatherAway(Transform[] qs)
        {
            gathering.AddRange(qs); for (int i = 0; i < qs.Length; i++) { int k = i; var at = stage.Pile.position + Vector3.up * (0.02f + 0.003f * k); Side(Fly(qs[k], () => at, Quaternion.Euler(90, 20, 0), new Vector3(0.2f, 0.3f, 1), 0.7f, 0.15f)); }
            yield return Wait(1.0f); if (qs.Length > 0) stage.Deck.gameObject.SetActive(true); foreach (var q in qs) { gathering.Remove(q); Destroy(q.gameObject); } yield return Wait(0.8f); stage.Deck.gameObject.SetActive(false);
        }
        readonly List<Transform> gathering = new List<Transform>();
    }
}
