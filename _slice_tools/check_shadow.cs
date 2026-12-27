using System; using System.Collections.Generic; using System.Linq; using System.Reflection; using Slice; using UnityEngine; using UnityEngine.Rendering.Universal;
// 播放中執行（第六版長影子）：自動玩各種路線，每半秒把同一格畫兩次（有、沒有長影子），確認只有地面和坐墊會變；人、臉、牌、鍋、食材、火焰上的像素都不能變
// ROUTE 換成 Full／Far／Skip／Join 或 leave:Firewood 這種寫法；FORCE 換成 -1（照遊戲的天色）或 0～1（每次取樣都假裝是那個天色，看最糟的情況）
const BindingFlags P = BindingFlags.Instance | BindingFlags.NonPublic; var g = SliceGame.Instance; g.Hold = true; g.Suite = null; g.LessonSeen = false; var st = g.Stage; var cam = st.Cam; string route = "ROUTE"; float force = FORCE; const int W = 960, H = 540;
bool leave = route.StartsWith("leave:"); g.Auto = new AutoPlayer(g, leave ? Route.LeaveCards : (Route)Enum.Parse(typeof(Route), route), null) { LeaveAt = leave ? route.Substring(6) : null }; g.Restart(Beat.Arrive, 21); g.LessonSeen = false; g.Hold = true;
var flat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); flat.SetColor("_BaseColor", Color.magenta); var fTarget = typeof(LightView).GetField("darkTarget", P); var data = cam.GetComponent<UniversalAdditionalCameraData>(); var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
Color32[] Shot() { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = null; return tex.GetPixels32(); }
int D(Color32 a, Color32 b) => Math.Max(Math.Abs(a.r - b.r), Math.Max(Math.Abs(a.g - b.g), Math.Abs(a.b - b.b)));
int samples = 0, withShadow = 0, worst = 0, badPixels = 0; float widest = 0; string where = "-", wideAt = "-"; var beats = new SortedDictionary<string, int>(); var bad = new List<string>();
for (int n = 0; n < 1400 && !g.Auto.Done && g.Flow.Current != Beat.Ended; n++)
{
    g.Advance(0.5f); float dark = st.Light.Dark, target = (float)fTarget.GetValue(st.Light); if (force >= 0) st.Light.SetDark(force, true); st.LongShadows(true); st.Tick(0); float kept = st.Light.Long.Kept; samples++;
    if (kept > 0.01f)
    {
        withShadow++; string b = g.Flow.Current + (g.CardStep == "" ? "" : ":" + g.CardStep); beats[b] = (beats.TryGetValue(b, out var c) ? c : 0) + 1; var on = Shot(); st.LongShadows(false); st.Tick(0); var off = Shot(); st.LongShadows(true); st.Tick(0);
        // 哪些像素是「地面和坐墊以外的東西」：地面、坐墊、背景塗成洋紅，柔邊的影子和光藏起來，剩下的就是（地面不能藏，不然埋在地下的木柴尾端會露出來）
        var hide = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => r.enabled && r.sharedMaterial != null && r.sharedMaterial.shader.name == "Slice/Soft").ToArray(); foreach (var r in hide) r.enabled = false; var floor = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => r.name == "Ground" || r.transform.root.name.StartsWith("Seat_")).Select(r => (r, m: r.sharedMaterial)).ToArray(); foreach (var f in floor) f.r.sharedMaterial = flat;
        var bg = cam.backgroundColor; cam.backgroundColor = Color.magenta; data.renderPostProcessing = false; var mask = Shot(); data.renderPostProcessing = true; cam.backgroundColor = bg; foreach (var r in hide) r.enabled = true; foreach (var f in floor) f.r.sharedMaterial = f.m; var key = new Color32(255, 0, 255, 255);
        int hit = 0, ground = 0, dimmed = 0; for (int y = 2; y < H - 2; y++) for (int x = 2; x < W - 2; x++)
        {
            int i = y * W + x; bool thing = true, clear = true; for (int k = -2; k <= 2 && (thing || clear); k++) { if (D(mask[i + k], key) < 8 || D(mask[i + k * W], key) < 8) thing = false; else clear = false; }
            int d = D(on[i], off[i]); if (clear) { ground++; if (d > 5) dimmed++; } if (!thing) continue; if (d > worst) { worst = d; where = $"{b} t={SliceClock.Now:0.0} px=({x},{H - y})"; } if (d > 5) hit++;
        }
        if (hit <= 4) hit = 0;      // 木柴貼地的尾端會被原本就有的貼地淡影蓋到一兩個像素，第五版也是這樣，不算
        badPixels += hit; if (hit > 0 && bad.Count < 6) bad.Add($"{b} t={SliceClock.Now:0.0}: {hit} px"); float share = dimmed / (float)Math.Max(1, ground); if (share > widest) { widest = share; wideAt = b; }
    }
    if (force >= 0) { st.Light.SetDark(dark, true); st.Light.SetDark(target); st.Tick(0); }
}
UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex); g.Auto = null; g.Input.Scripted = true;
return $"{(badPixels == 0 && withShadow > 0 ? "ok  " : "FAIL")} {route} force={force}: samples {samples}, with shadow {withShadow}; other things: worst {worst}/255 at {where}, pixels over 5: {badPixels} {string.Join(" | ", bad)}; ground dimmed at most {widest:P0} ({wideAt}); steps " + string.Join(" ", beats.Select(k => k.Key + "=" + k.Value));
