using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Slice
{
    // 固定斜角，只移動目標點和推近距離。角度在 greybox_layout.json，作者 2026-12-25 確認，要改先問作者。
    public sealed class CameraRig
    {
        public readonly Camera Cam; readonly Camera bars; readonly Quaternion rot; readonly JToken shots; Vector3 at, from, to; float h, h0, h1, t = 1, dur = 1;
        public CameraRig(JToken cfg, JToken shots)
        {
            this.shots = shots; var g = new GameObject("SliceCamera") { tag = "MainCamera" }; Cam = g.AddComponent<Camera>(); var d = g.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; d.dithering = true; d.renderShadows = false; g.AddComponent<AudioListener>();      // 後製只有火焰的光暈和防色階；不開 Tonemapping
            bars = new GameObject("Bars").AddComponent<Camera>(); bars.clearFlags = CameraClearFlags.SolidColor; bars.backgroundColor = Color.black; bars.cullingMask = 0; bars.depth = -10; bars.enabled = false;
            Cam.fieldOfView = cfg.F("verticalFovDeg"); Cam.nearClipPlane = 0.3f; Cam.farClipPlane = 80; Cam.clearFlags = CameraClearFlags.SolidColor; rot = Quaternion.Euler(cfg.F("elevationDeg"), -cfg.F("azimuthDeg"), 0); Cut("walk");
        }
        public float HeightM => h;
        public void Fit(Rect r) { if (Cam.rect == r) return; Cam.rect = r; bars.enabled = r.width < 1 || r.height < 1; }      // 黑邊由後面那台只清黑色的鏡頭負責
        public void Cut(string name) { at = shots[name]["target"].V3(); h = shots[name].F("frameHeightM"); t = 1; Apply(); }
        public void Go(string name) { from = at; to = shots[name]["target"].V3(); h0 = h; h1 = shots[name].F("frameHeightM"); dur = shots.F("easeSec"); t = 0; if (Motion.Reduce) Tick(dur); }
        public void Tick(float dt) { if (t < 1) { t = Motion.Reduce ? 1 : Mathf.Min(1, t + dt / dur); float e = Ease.Smooth(t); at = Vector3.Lerp(from, to, e); h = Mathf.Lerp(h0, h1, e); Apply(); } }
        void Apply() { Cam.transform.rotation = rot; Cam.transform.position = at - rot * Vector3.forward * (h / (2f * Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad))); }
        public Vector2 View(Vector3 world) { var v = Cam.WorldToViewportPoint(world); return new Vector2(v.x, v.y); }
    }

    // 火光和天色。亮度只讀 FirePower，和火聲同一個數值；「減少動態」只壓平燈光。
    public sealed class LightView
    {
        // 長影子：照在東西上的光維持原本的角度，影子的角度另外算，所以角色的明暗不會跟著影子變。影子淡完就不再畫影子圖，畫面和沒有長影子時一樣
        public readonly SunShadow Long; readonly JToken lng; Vector3 litDir = Vector3.forward;
        void CastLong(float dt)
        {
            var lit = -sun.transform.forward; litDir = new Vector3(-lit.x, 0, -lit.z).normalized; Long.Tick(dark, ReduceMotion, dt); bool on = Long.Kept > 0.001f; sun.shadows = on ? LightShadows.Soft : LightShadows.None; Shader.SetGlobalVector("_SliceLit", new Vector4(lit.x, lit.y, lit.z, on ? 1 : 0)); if (!on) return;
            sun.transform.rotation = Quaternion.Euler(Mathf.Atan(lng.F("castHeightM") / Long.LengthM) * Mathf.Rad2Deg, lng.F("azimuthDeg"), 0); Shader.SetGlobalFloat("_SliceShadowKept", Long.Kept); Shader.SetGlobalVector("_SliceShadow", new Vector4(lng.F("blurFootM"), lng.F("blurEndM"), lng.F("castHeightM"), lng.F("endLeft")));
        }

        readonly Light fire, sun; readonly JToken night, dusk; readonly FirePower power; readonly Camera cam; readonly Transform[] flames; readonly Vector3[] flameScale; readonly float easeSec; float dark, darkTarget; double shown = 1; float boost = 1, boostTo = 1, boostRate = 1;
        public bool ReduceMotion { get => Motion.Reduce; set => Motion.Reduce = value; } public float Dark => dark;
        public LightView(JToken night, JToken cfg, JToken lng, FirePower power, Camera cam, Transform campfire)
        {
            this.lng = lng; Long = new SunShadow(lng); this.night = night; dusk = cfg["dusk"]; easeSec = cfg.F("easeSec"); this.power = power; this.cam = cam; fire = new GameObject("FireLight").AddComponent<Light>(); fire.type = LightType.Point; fire.range = night["fire"].F("range"); fire.transform.position = campfire.position + Vector3.up * night["fire"].F("heightM");
            sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.None; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.fog = false;
            flames = campfire.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Flame")).ToArray(); flameScale = flames.Select(f => f.localScale).ToArray(); Tick(0);
        }
        public void SetBoost(float v, float sec) { boostTo = v; boostRate = sec <= 0 ? 1e9f : Mathf.Abs(v - boost) / sec; }      // 只調燈光，不碰火勢數值和火聲
        public Vector3 SunDir => litDir;      // 光照的方向，不是影子的方向
        public void SetDark(float v, bool now = false) { darkTarget = v; if (now) dark = v; }
        public void Tick(float dt)
        {
            dark = Mathf.MoveTowards(dark, darkTarget, dt / easeSec); boost = Mathf.MoveTowards(boost, boostTo, dt * boostRate); double p = ReduceMotion ? 1 : power.Value; shown += (p - shown) * Ease.Follow(3, dt); float k = (float)shown, e = Mathf.Lerp(dusk.F("exposure"), 1, dark);
            Color Mix(JToken a, JToken b) => (Color.Lerp(a.Linear().linear, b.Linear().linear, dark) * e).gamma;
            RenderSettings.ambientLight = Mix(dusk["ambientLinear"], night["ambientLinear"]); sun.color = Color.Lerp(dusk["sunLinear"].Linear().linear, night["moon"]["colorLinear"].Linear().linear, dark).gamma; sun.intensity = Mathf.Lerp(dusk.F("sunIntensity"), night["moon"].F("intensity"), dark) * e; sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(dusk.F("elevationDeg"), night["moon"].F("elevationDeg"), dark), Mathf.Lerp(dusk.F("azimuthDeg"), night["moon"].F("azimuthDeg"), dark), 0); CastLong(dt);
            Shader.SetGlobalFloat("_SliceCharDim", (1 - night.F("characterSky")) * dark); fire.range = Mathf.Lerp(dusk.F("fireRange"), night["fire"].F("range"), dark);
            cam.backgroundColor = Color.Lerp(dusk["skyLinear"].Linear().linear, new Color(0.02f, 0.025f, 0.05f), dark).gamma;
            var c = night["fire"]["colorLinear"].Linear().linear; c.g *= Mathf.Lerp(0.92f, 1.12f, Mathf.InverseLerp(0.8f, 1.4f, k)); fire.color = c.gamma; fire.intensity = Mathf.Lerp(dusk.F("fireIntensity"), night["fire"].F("intensity"), dark) * k * k * boost;       // 越旺越亮、偏黃一點
            for (int i = 0; i < flames.Length; i++) { float sway = ReduceMotion ? 0 : Mathf.Sin((float)SliceClock.Now * (1.1f + i * 0.37f) + i * 2); flames[i].localScale = Vector3.Scale(flameScale[i], new Vector3(1 + 0.02f * sway, k * (1 + 0.035f * sway), 1 + 0.02f * sway)); flames[i].localRotation = Quaternion.Euler(0, 0, 1.6f * sway); }
        }
        public float FireIntensity => fire.intensity;
    }

    // 鍋上的蒸氣：柔邊圓慢慢往上飄，香氣越高越多
    public sealed class Steam
    {
        readonly Transform[] puffs; readonly float[] age; readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock(); readonly System.Random rng = new System.Random(5); readonly Camera cam; float debt; int next; public Vector3 At; public float Rate, Alpha = 0.34f;
        public Steam(Material soft, Texture2D blob, Camera cam, int n = 26) { this.cam = cam; puffs = Enumerable.Range(0, n).Select(_ => { var q = Stage.Quad("Steam", soft); return q; }).ToArray(); age = puffs.Select(_ => 99f).ToArray(); foreach (var p in puffs) p.gameObject.SetActive(false); this.blob = blob; }
        readonly Texture2D blob;
        public void Puff(int n) { for (int i = 0; i < n; i++) { int k = next++ % puffs.Length; age[k] = 0; puffs[k].position = At + new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f) * 0.22f; puffs[k].gameObject.SetActive(true); } }
        public void Clear() { Rate = 0; for (int i = 0; i < age.Length; i++) { age[i] = 99; puffs[i].gameObject.SetActive(false); } }
        public void Tick(float dt)
        {
            debt += Rate * dt; Alpha = Mathf.Lerp(0.10f, 0.32f, Rate / 6); while (debt > 1) { debt--; Puff(1); }
            for (int i = 0; i < puffs.Length; i++) { if (age[i] > 2.6f) { if (puffs[i].gameObject.activeSelf) puffs[i].gameObject.SetActive(false); continue; } age[i] += dt; float t = age[i] / 2.6f; puffs[i].position += new Vector3(0.05f * Mathf.Sin(t * 5 + i), 0.36f, 0) * dt; puffs[i].rotation = cam.transform.rotation; puffs[i].localScale = Vector3.one * Mathf.Lerp(0.20f, 0.62f, t); mpb.SetTexture("_BaseMap", blob); mpb.SetColor("_BaseColor", new Color(1, 0.95f, 0.88f, Alpha * Ease.Env(t, 0.3f))); puffs[i].GetComponent<Renderer>().SetPropertyBlock(mpb); }
        }
    }

    // 場景和道具。位置都讀 JSON。
    public sealed class Stage
    {
        public readonly SliceLibrary Lib; public readonly JObject Layout, Flow; public readonly CameraRig Rig; public readonly LightView Light; public readonly Steam Steam; public readonly Dictionary<Actor, Puppet> Cast = new Dictionary<Actor, Puppet>(); public readonly Dictionary<Actor, CardFan> Fans = new Dictionary<Actor, CardFan>();
        public readonly Transform Campfire, Pot, Soup, Tomato, Chili, BowlPlayer, BowlStranger, Keepsake, Pile, FarMat, NearMat, GrandpaMat, Deck; public readonly List<Transform> Logs = new List<Transform>(); readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        public Camera Cam => Rig.Cam; readonly Foreground front; readonly List<Contact> contacts = new List<Contact>(); readonly List<Transform> seats = new List<Transform>(); sealed class Contact { public Transform Quad, Of; public Func<float> Size; public float Lift; }
        public Vector3 Place(string n) => Flow["places"][n].V3();
        public Vector3 Seat(Actor a) => Layout["scene"]["seats"][Key(a)]["pos"].V3();
        public Vector3 SeatLook(Actor a) => Layout["scene"]["seats"][Key(a)]["lookAt"].V3();
        public static string Key(Actor a) => a.ToString().ToLowerInvariant();

        public Stage(SliceLibrary lib, FirePower power)
        {
            Lib = lib; Layout = JObject.Parse(lib.layout.text); Flow = JObject.Parse(lib.flow.text); var sc = Layout["scene"]; Rig = new CameraRig(sc["camera"], Flow["camera"]);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "Ground"; Object.Destroy(ground.GetComponent<Collider>()); ground.transform.localScale = new Vector3(8, 1, 8); ground.GetComponent<Renderer>().sharedMaterial = lib.Mat("Ground");
            Campfire = Model("Campfire", sc["campfire"].V3(), "Prop"); Light = new LightView(sc["light"], Flow["light"], Flow["longShadow"], power, Cam, Campfire); Steam = new Steam(lib.Mat("Soft"), lib.Tex("soft_blob"), Cam);
            foreach (Actor a in Enum.GetValues(typeof(Actor)))
            {
                var shadow = Quad("Shadow_" + a, lib.Mat("Soft"));
                var p = new Puppet(a, lib.Model(a + "_Sit"), lib.Model(a + "_Stand"), lib.Mat("Character"), lib.Mat("CharacterHand"), shadow); p.Root.position = Seat(a); p.Face(SeatLook(a)); Cast[a] = p; contacts.Add(new Contact { Quad = shadow, Of = p.Root, Size = () => p.Standing ? Flow["shadow"].F("standM") : Flow["shadow"].F("sitM") });
                if (a != Actor.Player) Fans[a] = new CardFan(Key(a), sc["fans"], lib.Mat("CardBack"), Flow["cardEdge"]);
            }
            Transform Under(string model, Vector3 at, float y, string mat) => Model(model, at + Vector3.up * y, mat);
            foreach (var a in new[] { Actor.Stranger, Actor.Grandpa }) { var u = sc["seats"][Key(a)]["under"]; var t = Under((string)u["model"], Seat(a), u.F("y"), (string)u["mat"]); if (a == Actor.Grandpa) GrandpaMat = t; seats.Add(t); }
            var pu = sc["seats"]["player"]["under"]; NearMat = Under((string)pu["model"], Seat(Actor.Player), pu.F("y"), (string)pu["mat"]); FarMat = Under("Seat_Mat", Place("farSeat"), pu.F("y"), "Prop"); seats.Add(NearMat); seats.Add(FarMat);
            Pot = Model("Pot", Place("potStart"), "Prop"); Pot.rotation = Quaternion.Euler(0, sc.F("potYawDeg"), 0); Part(Pot, "PotBody").GetComponent<Renderer>().sharedMaterial = lib.Mat("Pot"); Soup = Part(Pot, "Soup"); Tomato = Model("Tomato", Place("tomato"), "Prop"); Chili = Model("Chili", Place("chili"), "Prop");
            BowlPlayer = Model("Bowl", Place("bowlPlayer"), "Prop"); BowlStranger = Model("Bowl", Place("bowlPlayer"), "Prop"); Keepsake = Model("Keepsake", Place("keepsakeStart"), "Prop"); Keepsake.localScale = Vector3.one * Flow.F("keepsakeScale"); var edge = Part(Keepsake, "KeepsakeEdge"); edge.GetComponent<Renderer>().sharedMaterial = lib.Mat("KeepsakeEdge"); edge.localScale = Vector3.Scale(edge.localScale, Flow["keepsakeEdgeScale"].V3());
            for (int i = 0; i < 3; i++) { var l = Model("Log_Single", Place("logs") + new Vector3(i == 2 ? 0.0f : (i - 0.5f) * 0.14f, i == 2 ? 0.095f : 0, 0.02f * i), "Prop"); l.rotation = Quaternion.Euler(0, 62 + i * 7, 0); Logs.Add(l); }
            void Prop(Transform t, string key) { float size = Flow["shadow"]["props"].F(key), up = t.position.y; contacts.Add(new Contact { Quad = Quad("Shadow_" + key, lib.Mat("Soft")), Of = t, Size = () => size, Lift = up }); }
            Prop(Pot, "pot"); Prop(Tomato, "tomato"); Prop(Chili, "chili"); Prop(BowlPlayer, "bowl"); Prop(BowlStranger, "bowl"); Prop(Keepsake, "keepsake"); Prop(Logs[0], "log"); Prop(Logs[2], "log"); front = new Foreground(Cam, lib.Mat("Soft"), Flow["foreground"]); if (lib.post != null) { var v = new GameObject("Post").AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = lib.post; }
            Deck = new GameObject("Deck").transform; Deck.position = sc["pile"].V3(); for (int i = 0; i < 6; i++) Slab(Deck, i, sc.F("pileYawDeg"), i == 5); Pile = new GameObject("Pile").transform; Pile.position = sc["pile"].V3(); Casters(); LongShadows(Light.Long.On); Reset();
        }

        // 長影子的開關。關掉就是第五版的淡影，也不多花時間
        public void LongShadows(bool on) { Light.Long.On = on; Cam.GetComponent<UniversalAdditionalCameraData>().renderShadows = on; }
        // 人和道具投影，地面和坐墊接影子；火焰、湯、牌、介面、前景都不參加
        void Casters()
        {
            foreach (var p in Cast.Values) foreach (var r in p.Root.GetComponentsInChildren<MeshRenderer>(true)) if (r.sharedMaterial.shader.name == "Slice/Toon") r.shadowCastingMode = ShadowCastingMode.On;
            foreach (var t in new[] { Pot, Tomato, Chili, BowlPlayer, BowlStranger, Keepsake, Campfire }.Concat(Logs)) foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) if (!r.name.StartsWith("Flame") && r.name != "Soup") r.shadowCastingMode = ShadowCastingMode.On;
            foreach (var t in seats) foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) r.material.SetFloat("_GetsShadow", 1);
        }

        public void Reset()
        {
            foreach (var t in new[] { Soup, Chili, BowlPlayer, BowlStranger, Deck, Keepsake }) t.gameObject.SetActive(false); foreach (var t in new[] { Pot, Tomato, FarMat, NearMat }) t.gameObject.SetActive(true);
            foreach (var l in Logs) l.gameObject.SetActive(true); foreach (Transform c in Pile) Object.Destroy(c.gameObject); foreach (var f in Fans.Values) { f.SetCount(0); f.Open = f.Rise = 0; f.Bob = f.Edge = f.EdgeWide = false; f.Lifted = -1; }
        }
        void Slab(Transform parent, int i, float yaw, bool top)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(c.GetComponent<Collider>()); c.transform.SetParent(parent, false); c.GetComponent<Renderer>().sharedMaterial = Lib.Mat(i % 2 == 0 ? "PileGap" : "PileCard"); c.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            c.transform.localScale = new Vector3(0.2f, 0.012f, 0.3f); c.transform.localPosition = new Vector3(0.006f * (i % 3 - 1), 0.007f + i * 0.0125f, 0.005f * (i % 2)); c.transform.localRotation = Quaternion.Euler(0, yaw + 4 * ((i * 7) % 5 - 2), 0);
            if (!top) return; var q = Quad("Top", Lib.Mat("CardBack")); q.SetParent(parent, false); q.localScale = new Vector3(0.2f, 0.3f, 1); q.localPosition = c.transform.localPosition + Vector3.up * 0.0075f; q.localRotation = c.transform.localRotation * Quaternion.Euler(90, 0, 0);
        }
        // 成對的牌正面朝上放到中間；第 k 張的位置固定，不靠亂數
        int onPile;
        public (Vector3 pos, Quaternion rot) PileSpot() { int k = onPile++; float a = k * 137.5f; return (Pile.position + new Vector3(0.10f * Mathf.Sin(a * Mathf.Deg2Rad), 0.02f + 0.0035f * k, 0.07f * Mathf.Cos(a * Mathf.Deg2Rad)), Quaternion.Euler(90, 20 + (k * 47) % 60 - 30, 0)); }
        public void ClearPile() { onPile = 0; foreach (Transform c in Pile) Object.Destroy(c.gameObject); }

        public Transform Model(string file, Vector3 pos, string mat)
        {
            var g = Object.Instantiate(Lib.Model(file)); g.name = file; g.transform.position = pos; foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = Lib.Mat(mat); r.shadowCastingMode = ShadowCastingMode.Off; } return g.transform;
        }
        public static void Kill(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
        public static Transform Part(Transform t, string name) => t.GetComponentsInChildren<Transform>(true).First(x => x.name == name);
        public static Transform Quad(string name, Material m) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = name; Kill(q.GetComponent<Collider>()); var r = q.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return q.transform; }
        public void Tint(Transform quad, string tex, Color c) { mpb.Clear(); mpb.SetTexture("_BaseMap", Lib.Tex(tex)); mpb.SetColor("_BaseColor", c); quad.GetComponent<Renderer>().SetPropertyBlock(mpb); }
        public Transform CardQuad(string tex) { var q = Quad("Card", Lib.Mat("CardBack")); SetCardFace(q, tex); return q; }
        public void SetCardFace(Transform q, string tex) { mpb.Clear(); mpb.SetTexture("_BaseMap", Lib.Tex(tex)); mpb.SetColor("_BaseColor", new Color(0.95f, 0.92f, 0.88f)); q.GetComponent<Renderer>().SetPropertyBlock(mpb); }

        // 腳下和道具下的淡影：黃昏順著夕陽拉長、偏冷紫；入夜縮短、往背火側偏。東西離地越高越淡。
        // 有長影子時只留貼地的一小圈，長影子淡掉時慢慢變回來。減少動態時不拉長，才不會跟著天色移動
        void Shadows()
        {
            var s = Flow["shadow"]; float dark = Light.Dark, stretch = Mathf.Lerp(s.F("duskStretch"), 1, dark); var sun = Light.SunDir; var tint = Color.Lerp(s["duskColor"].Linear(), s["nightColor"].Linear(), dark); float alpha = Mathf.Lerp(s.F("dusk"), s.F("night"), dark), kept = Light.Long.Kept; stretch = Motion.Reduce ? 1 : Mathf.Lerp(stretch, 1, kept); alpha *= Mathf.Lerp(1, Flow["longShadow"].F("contact"), kept);
            foreach (var c in contacts)
            {
                bool on = c.Of.gameObject.activeInHierarchy; if (c.Quad.gameObject.activeSelf != on) c.Quad.gameObject.SetActive(on); if (!on) continue; float size = c.Size(), k = size / s.F("sitM"); var p = c.Of.position; float high = Mathf.Clamp01((p.y - c.Lift) / 0.45f); var away = new Vector3(p.x, 0, p.z).normalized;
                c.Quad.position = new Vector3(p.x, 0.006f, p.z) + away * (s.F("awayFromFireM") * k) + sun * ((stretch - 1) * 0.5f * size); c.Quad.rotation = Quaternion.LookRotation(Vector3.down, sun); c.Quad.localScale = new Vector3(size, size * stretch, 1); tint.a = alpha * (1 - 0.8f * high); Tint(c.Quad, "soft_blob", tint);
            }
        }
        public void Tick(float dt)
        {
            Rig.Tick(dt); Light.Tick(dt); foreach (var p in Cast.Values) p.Tick(dt); var gp = Cast[Actor.Grandpa].Root.position; GrandpaMat.position = new Vector3(gp.x, GrandpaMat.position.y, gp.z);      // 坐墊跟著爺爺挪
            foreach (var kv in Fans) { var p = Cast[kv.Key]; if (kv.Value.Count > 0 && p.CardHand >= 0) kv.Value.Tick(Cam, p.HandWorld(p.CardHand), dt); }
            Shadows(); front.Tick(Rig.HeightM, Light.Dark, dt); Steam.At = Pot.position + Vector3.up * 0.24f; Steam.Tick(dt);
        }
    }
}
