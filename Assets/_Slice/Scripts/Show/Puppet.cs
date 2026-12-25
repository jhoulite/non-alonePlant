using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Slice
{
    public enum Move { None, Nod, Wave, Point, Give, Ask, Bow, Smile, Laugh, Wry, Eat, Tap, Toss }

    // 切片替身：8 個部件直接轉。姿勢是「目標值」，每一步慢慢靠過去；動作（點頭、鞠躬…）疊在上面。
    public sealed class Puppet
    {
        sealed class Rig
        {
            public GameObject go; public Transform body, head, eyes, legL, legR; public readonly Transform[] up = new Transform[2], low = new Transform[2], hold = new Transform[2]; public readonly Quaternion[] upRest = new Quaternion[2], lowRest = new Quaternion[2];
            public Quaternion bodyRest, headRest; public float bodyY;
            public Rig(GameObject g)
            {
                go = g; Transform T(string n) => g.GetComponentsInChildren<Transform>(true).First(x => x.name == n);
                body = T("Body"); head = T("Head"); eyes = T("Eyes"); legL = T("Leg_L"); legR = T("Leg_R"); bodyRest = body.localRotation; headRest = head.localRotation; bodyY = body.localPosition.y;
                for (int i = 0; i < 2; i++) { string s = i == 0 ? "_L" : "_R"; up[i] = T("ArmUpper" + s); low[i] = T("ArmLower" + s); hold[i] = T("Hold" + s); upRest[i] = up[i].localRotation; lowRest[i] = low[i].localRotation; }
            }
        }
        static readonly Dictionary<Move, float> Length = new Dictionary<Move, float> { { Move.Nod, 1.1f }, { Move.Wave, 1.7f }, { Move.Point, 1.7f }, { Move.Give, 1.5f }, { Move.Ask, 2.0f }, { Move.Bow, 2.2f }, { Move.Smile, 2.0f }, { Move.Laugh, 2.8f }, { Move.Wry, 3.6f }, { Move.Eat, 6.0f }, { Move.Tap, 0.28f }, { Move.Toss, 0.8f } };

        public readonly Actor Actor; public readonly Transform Root; public readonly Transform Shadow;
        readonly Rig sit, stand; Rig rig; readonly Material body, hand; readonly System.Random blink;

        // 目標姿勢
        public float Lean, Roll, Yaw; public Vector3? Look; public Vector3? HandL, HandR; public bool EyesClosed; public void ResetBlink() { blinkUntil = 0; nextBlink = 2 + (int)Actor; }
        public float LegReach = 1; float legReach = 1;      // 坐著時腿伸多遠：1＝原本，小於 1 膝蓋弓高、腳收回來
        public float EyesOpen => rig.eyes.localScale.y; public float Follow = 5; public int CardHand = -1;      // CardHand：0 左 1 右 -1 沒拿牌
        // 目前值
        float lean, roll, yaw; Quaternion headRot; readonly Vector3[] handAt = new Vector3[2]; readonly float[] handW = new float[2]; double nextBlink, blinkUntil;
        Move move; float moveT; Vector3 moveAt; float walk, walkW; public float WalkSpeed;
        public bool Standing { get; private set; }
        public bool Moving => move != Move.None;
        public System.Action Footstep;

        public Puppet(Actor actor, GameObject sitModel, GameObject standModel, Material body, Material hand, Transform shadow)
        {
            Actor = actor; Root = new GameObject("Actor_" + actor).transform; this.body = body; this.hand = hand; Shadow = shadow; blink = new System.Random(100 + (int)actor);
            Rig Make(GameObject m) { var g = Object.Instantiate(m, Root, false); g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = body; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } return new Rig(g); }
            sit = Make(sitModel); stand = Make(standModel); SetStanding(false); headRot = rig.head.rotation; nextBlink = 2 + (int)actor;
        }
        public void SetStanding(bool on) { Standing = on; rig = on ? stand : sit; sit.go.SetActive(!on); stand.go.SetActive(on); }
        public void Snap() { lean = Lean; roll = Roll; yaw = Yaw; Tick(0.0001f); Tick(5f); }
        public Vector3 HeadTop => rig.head.position + Vector3.up * 0.62f;
        public Vector3 HeadAt => rig.head.position + Vector3.up * 0.27f;
        public Vector3 HandWorld(int side) => rig.hold[side].position;
        public Vector3 HoldRest(int side) => Root.InverseTransformPoint(rig.hold[side].position);
        public void Face(Vector3 world) { var d = world - Root.position; d.y = 0; if (d.sqrMagnitude > 1e-4f) Root.rotation = Quaternion.LookRotation(d); }
        public void Play(Move m, Vector3? at = null) { move = m; moveT = 0; moveAt = at ?? Root.position + Root.forward * 2; }
        public void StopMove() => move = Move.None;

        public void Tick(float dt)
        {
            float k = Ease.Follow(Follow, dt); lean = Mathf.Lerp(lean, Lean, k); roll = Mathf.Lerp(roll, Roll, k); yaw = Mathf.Lerp(yaw, Yaw, k);
            float addLean = 0, addYaw = 0, headPitch = 0, headRoll = 0, headYaw = 0, squint = 0; Vector3? hl = null, hr = null; float force = 0;
            if (move != Move.None)
            {
                moveT += dt / Length[move]; float t = Mathf.Clamp01(moveT), e = Ease.Env(t); force = e; float stand = Standing ? 0.32f : 0;
                Vector3 S(float x, float y, float z) => new Vector3(x, y + stand, z);
                switch (move)
                {
                    case Move.Nod: headPitch = 13 * (1 - Mathf.Cos(t * Mathf.PI * 4)); break;
                    case Move.Wave: hr = S(0.42f + 0.09f * Mathf.Sin(t * 22), 0.88f, 0.16f); break;
                    case Move.Point: { var d = Root.InverseTransformPoint(moveAt) - S(0.2f, 0.45f, 0); hr = S(0.2f, 0.45f, 0) + d.normalized * 0.75f; addLean = 8 * e; break; }
                    case Move.Give: hl = S(-0.1f, 0.4f, 0.62f); hr = S(0.1f, 0.4f, 0.62f); addLean = 14 * e; break;
                    case Move.Ask: headRoll = -20 * e; hr = S(0.4f, 0.52f, 0.36f); break;
                    case Move.Bow: addLean = 50 * e; headPitch = 14 * e; break;
                    case Move.Smile: squint = 0.65f * e; headRoll = 6 * Mathf.Sin(t * 9) * e; break;
                    case Move.Laugh: squint = 0.75f * e; addLean = (5 + 3.2f * Mathf.Sin(t * 46)) * e; headPitch = -8 * e; break;
                    case Move.Wry: squint = 0.5f * e; headPitch = 16 * e; headRoll = 11 * e; headYaw = 10 * Mathf.Sin(t * 13) * e; addLean = (13 + 2.6f * Mathf.Sin(t * 40)) * e; addYaw = 5 * Mathf.Sin(t * 13) * e; hl = S(-0.2f, 0.12f, 0.3f); hr = S(0.2f, 0.12f, 0.3f); break;      // 肩膀垂下、輕輕抖著笑
                    case Move.Eat: { float bite = Mathf.Abs(Mathf.Sin(t * 14)); if (Actor == Actor.Player) { hl = S(-0.44f, 0.5f + 0.09f * bite, 0.24f); headYaw = -14 * e; headPitch = 7 * bite * e; break; }      // 玩家背對鏡頭，碗端在左邊才看得到
                        hl = S(-0.09f, 0.47f + 0.07f * bite, 0.36f); hr = S(0.09f, 0.47f + 0.07f * bite, 0.36f); headPitch = 9 * bite * e; squint = 0.55f * e; break; }
                    case Move.Tap: hr = S(0.16f, 0.34f - 0.14f * Mathf.Sin(t * Mathf.PI), 0.56f); addLean = 5 * e; force = 1; break;
                    case Move.Toss: hr = Vector3.Lerp(S(0.24f, 0.3f, 0.1f), S(0.1f, 0.62f, 0.62f), Ease.Smooth(t * 1.6f)); addLean = 10 * e; break;
                }
                if (moveT >= 1) move = Move.None;
            }
            // 走路：輕晃加擺腿（切片暫用）
            walkW = Mathf.MoveTowards(walkW, WalkSpeed > 0 ? 1 : 0, dt * 4); if (walkW > 0) { float before = Mathf.Sin(walk); walk += dt * (2.2f + WalkSpeed * 4.2f); if (WalkSpeed > 0 && before * Mathf.Sin(walk) < 0) Footstep?.Invoke(); }
            float swing = Mathf.Sin(walk) * walkW; if (Standing) { rig.legL.localRotation = Quaternion.Euler(swing * 26, 0, 0); rig.legR.localRotation = Quaternion.Euler(-swing * 26, 0, 0); }
            legReach = Mathf.Lerp(legReach, LegReach, k); if (!Standing) rig.legL.localScale = rig.legR.localScale = new Vector3(1, 1 + (1 - legReach) * 0.6f, legReach);
            var bp = rig.body.localPosition; bp.y = rig.bodyY + 0.022f * Mathf.Abs(Mathf.Cos(walk)) * walkW; rig.body.localPosition = bp;
            rig.body.localRotation = Quaternion.AngleAxis(yaw + addYaw, Vector3.up) * Quaternion.Euler(lean + addLean, 0, roll + swing * 3.5f);
            // 頭：看著某個點，最多轉 80 度
            var fwd = Root.forward; var want = Look.HasValue ? Look.Value - HeadAt : fwd * 2 + Vector3.down * 0.2f; var flat = Vector3.RotateTowards(fwd, new Vector3(want.x, 0, want.z).normalized, 80 * Mathf.Deg2Rad, 0);
            var dir = flat * new Vector2(want.x, want.z).magnitude + Vector3.up * want.y; headRot = Quaternion.Slerp(headRot, Quaternion.LookRotation(dir), Ease.Follow(Follow * 1.2f, dt)); rig.head.rotation = headRot * Quaternion.Euler(headPitch, headYaw, headRoll);
            Arm(0, hl ?? HandL, hl.HasValue ? force : 0, dt, swing); Arm(1, hr ?? HandR, hr.HasValue ? force : 0, dt, -swing);
            // 眨眼
            if (SliceClock.Now > nextBlink) { blinkUntil = SliceClock.Now + 0.13; nextBlink = SliceClock.Now + 2.5 + blink.NextDouble() * 4; }
            float open = EyesClosed ? 0.12f : SliceClock.Now < blinkUntil ? 0.12f : 1 - squint; var s = rig.eyes.localScale; s.y = Mathf.Lerp(s.y, open, Ease.Follow(24, dt)); rig.eyes.localScale = s;
            for (int i = 0; i < 2; i++) { var r = rig.low[i].GetComponent<Renderer>(); var m = i == CardHand ? hand : body; if (r.sharedMaterial != m) r.sharedMaterial = m; }
        }

        // 兩段手臂：給手的位置（座位座標），算上臂與前臂角度；權重 0 就是模型原本的姿勢
        void Arm(int i, Vector3? target, float force, float dt, float swing)
        {
            var up = rig.up[i]; var low = rig.low[i]; var hold = rig.hold[i]; up.localRotation = rig.upRest[i] * Quaternion.Euler(swing * 18, 0, 0); low.localRotation = rig.lowRest[i];
            var rest = Root.InverseTransformPoint(hold.position); if (handW[i] < 0.01f) handAt[i] = rest;
            float k = Ease.Follow(move == Move.Tap ? 40 : Follow * 1.3f, dt); handW[i] = Mathf.Lerp(handW[i], target.HasValue ? 1 : 0, k); if (target.HasValue) handAt[i] = Vector3.Lerp(handAt[i], target.Value, k);
            if (handW[i] < 0.01f) return;
            float a = Vector3.Distance(up.position, low.position), b = Vector3.Distance(low.position, hold.position); var to = Root.TransformPoint(handAt[i]) - up.position; float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.005f); var dir = to.normalized;
            var bend = Vector3.ProjectOnPlane(Root.right * (i == 1 ? 1 : -1) - Root.up * 0.6f, dir).normalized; float cos = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1f, 1f); var elbow = up.position + dir * (a * cos) + bend * (a * Mathf.Sqrt(1 - cos * cos)); var at = up.position + dir * d;
            var u0 = up.rotation; var u1 = Quaternion.FromToRotation(Vector3.down, elbow - up.position); var l1 = Quaternion.FromToRotation(Vector3.down, at - elbow); var l0 = low.rotation;
            up.rotation = Quaternion.Slerp(u0, u1, handW[i]); low.rotation = Quaternion.Slerp(l0, l1, handW[i]);
        }
    }
}
