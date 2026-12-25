"""牌面與按鈕圖案（灰盒近似版，依 UIUX 2026-12-25 的描述用程式畫）。
輸出到 Assets/_Slice/Textures/。座標用 0–100，4 倍取樣後縮小。
"""
import math, os, sys
from PIL import Image, ImageDraw, ImageChops

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "_Slice", "Textures")
os.makedirs(OUT, exist_ok=True)
SIZE, SS = 512, 4
N = SIZE * SS
K = N / 100.0
INK, CREAM = (0x1E, 0x1B, 0x1A), (0xF2, 0xEB, 0xDD)


class Mask:
    def __init__(self):
        self.im = Image.new("L", (N, N), 0)
        self.d = ImageDraw.Draw(self.im)

    def poly(self, pts, v=255):
        self.d.polygon([(x * K, y * K) for x, y in pts], fill=v)

    def ell(self, cx, cy, rx, ry=None, v=255):
        ry = rx if ry is None else ry
        self.d.ellipse([(cx - rx) * K, (cy - ry) * K, (cx + rx) * K, (cy + ry) * K], fill=v)

    def rrect(self, x0, y0, x1, y1, r=0, v=255):
        self.d.rounded_rectangle([x0 * K, y0 * K, x1 * K, y1 * K], radius=r * K, fill=v)

    def line(self, x0, y0, x1, y1, w, v=255, cap=True):
        dx, dy = x1 - x0, y1 - y0
        L = math.hypot(dx, dy)
        nx, ny = -dy / L * w / 2, dx / L * w / 2
        self.poly([(x0 + nx, y0 + ny), (x1 + nx, y1 + ny), (x1 - nx, y1 - ny), (x0 - nx, y0 - ny)], v)
        if cap:
            self.ell(x0, y0, w / 2, v=v)
            self.ell(x1, y1, w / 2, v=v)

    def taper(self, pts, radius, v=255, steps=240):
        """沿三次貝茲曲線放圓，半徑由 radius(t) 決定。"""
        p0, p1, p2, p3 = pts
        for i in range(steps + 1):
            t = i / steps
            u = 1 - t
            x = u**3 * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t**3 * p3[0]
            y = u**3 * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t**3 * p3[1]
            self.ell(x, y, radius(t), v=v)

    def spline(self, pts, widths, steps=240):
        """通過每一點的平滑曲線，粗細在各點之間漸變。"""
        P = [pts[0]] + pts + [pts[-1]]; n = len(pts) - 1
        for k in range(steps + 1):
            u = k / steps * n; i = min(int(u), n - 1); t = u - i; a, b, c, e = P[i:i + 4]
            x, y = (0.5 * (2 * q + (r - p) * t + (2 * p - 5 * q + 4 * r - w) * t * t + (3 * q - p - 3 * r + w) * t**3) for p, q, r, w in zip(a, b, c, e))
            self.ell(x, y, (widths[i] + (widths[i + 1] - widths[i]) * t) / 2)

    def star(self, cx, cy, r1, r2, n=5, v=255, rot=-90):
        pts = []
        for i in range(n * 2):
            r = r1 if i % 2 == 0 else r2
            a = math.radians(rot + i * 180 / n)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
        self.poly(pts, v)

    def save(self, name, color):
        a = self.im.resize((SIZE, SIZE), Image.LANCZOS)
        im = Image.new("RGBA", (SIZE, SIZE), color + (0,))
        im.putalpha(a)
        im.save(os.path.join(OUT, name + ".png"))


def tomato():
    # 蒂：五片往外垂的短葉，外圍留一圈白，不做成星形
    m = Mask(); m.ell(50, 57, 38)
    leaves = [((50, 21), (38, 13), (24, 17), (17, 32)), ((50, 21), (62, 13), (76, 17), (83, 32)),
              ((50, 21), (43, 24), (37, 32), (36, 43)), ((50, 21), (57, 24), (63, 32), (64, 43))]
    for grow, v in ((3.4, 0), (0, 255)):
        for l in leaves:
            m.taper(l, lambda t: 5.6 * (1 - t) ** 0.6 + 0.8 + grow, v=v)
    m.line(50, 21, 53, 8, 6.5)
    return m

def chili():
    m = Mask()
    m.taper([(74, 27), (76, 62), (52, 84), (12, 84)], lambda t: 15.5 * (1 - t) ** 0.62 + 0.9)
    m.line(74, 17, 82, 6, 8)
    return m

def pot():
    m = Mask()
    m.poly([(14, 32), (86, 32), (75, 78), (25, 78)])
    m.rrect(3, 38, 22, 50, 5); m.rrect(78, 38, 97, 50, 5)
    return m

def firewood():
    # 三根圓木的端面疊成品字形，每個端面一圈白環
    m = Mask()
    for cx, cy in ((50, 29), (27.5, 69), (72.5, 69)):
        m.ell(cx, cy, 22); m.ell(cx, cy, 14.5, v=0); m.ell(cx, cy, 10)
    return m

def spoon():
    m = Mask(); m.ell(50, 27, 18, 23); m.line(50, 45, 50, 91, 9)
    return m

def fish():
    m = Mask()
    a, b = Mask(), Mask()
    a.ell(41, 83, 52); b.ell(41, 17, 52)
    m.im = ImageChops.multiply(a.im, b.im); m.d = ImageDraw.Draw(m.im)
    m.poly([(66, 50), (95, 25), (95, 75)])
    m.ell(20, 45.5, 4.4, v=0)
    return m

def mushroom():
    m = Mask(); m.ell(50, 54, 42)
    m.d.rectangle([0, 54 * K, N, N], fill=0)
    m.rrect(37, 50, 63, 90, 8)
    return m

def tent():
    m = Mask(); m.poly([(50, 12), (4, 86), (96, 86)]); m.poly([(50, 42), (36, 86.5), (64, 86.5)], 0)
    return m

def blanket():
    # 兩道橫的白條，上下都有短流蘇
    m = Mask(); m.rrect(12, 21, 88, 79, 1)
    m.rrect(12, 34, 88, 41, 0, v=0); m.rrect(12, 59, 88, 66, 0, v=0)
    for i in range(7):
        x = 12 + i * (76 - 6.4) / 6
        m.rrect(x, 8, x + 6.4, 24, 1); m.rrect(x, 76, x + 6.4, 92, 1)
    return m

def smoke():
    # UIUX 2026-12-25 第三版：粗短的木頭加一縷煙（細橫木加兩道煙會像香菸，不要改回去）
    m = Mask()
    m.poly([(24, 62), (58, 62), (62, 52), (71, 55), (68, 62), (80, 62), (88, 68), (82, 74), (90, 81), (81, 87), (85, 94), (24, 94)])
    for rx, ry, v in ((13, 16, 255), (9.5, 12.2, 0), (6.2, 8.4, 255), (2.6, 3.8, 0)): m.ell(24, 78, rx, ry, v=v)
    m.line(44, 72, 62, 72, 3, v=0, cap=False); m.line(52, 84, 72, 84, 3, v=0, cap=False)
    m.spline([(50, 64), (42, 50), (56, 36), (44, 21), (54, 5)], [9, 9, 8, 5.5, 1.5])
    return m


# 手勢與提示（切片暫用，UIUX 還沒看過）
def q_mark():
    m = Mask()
    m.taper([(27, 33), (27, 4), (76, 4), (74, 34)], lambda t: 7.2)
    m.taper([(74, 34), (72, 50), (50, 48), (50, 67)], lambda t: 7.2)
    m.ell(50, 87, 8.6)
    return m

def g_nod():     # 點頭：低著的側臉，頭後方兩道弧線表示點動
    m = Mask(); m.ell(43, 51, 22); m.poly([(23, 52), (5, 76), (34, 71)]); m.line(56, 69, 62, 86, 18)
    for r in (31, 42): m.spline([(43 + r * math.cos(math.radians(a)), 51 + r * math.sin(math.radians(a))) for a in (-78, -52, -26, 0)], [6.5] * 4)
    m.ell(32, 55, 3.4, v=0)
    return m

def g_point():   # 指：握拳伸出食指
    m = Mask(); m.rrect(8, 36, 56, 82, 14); m.line(44, 44, 90, 44, 13); m.line(28, 40, 42, 24, 12)
    for y in (58, 70): m.rrect(34, y - 1.4, 58, y + 1.4, 1, v=0)
    return m

def g_give():    # 遞：攤平的手，上面的東西往外送
    m = Mask(); m.taper([(8, 66), (28, 86), (62, 88), (92, 66)], lambda t: 7.5); m.ell(34, 48, 15)
    m.line(56, 48, 76, 48, 8); m.poly([(96, 48), (72, 33), (72, 63)])
    return m

def g_ask():     # 詢問：歪著的頭，旁邊一個小問號
    m = Mask(); m.ell(35, 42, 22); m.line(26, 74, 44, 82, 27)
    m.taper([(68, 24), (68, 6), (95, 6), (93, 25)], lambda t: 4.6); m.taper([(93, 25), (92, 34), (81, 33), (81, 43)], lambda t: 4.6); m.ell(81, 56, 5.4)
    return m

def g_bow():     # 鞠躬：側面，上身往前彎，兩條腿踩在地面線上
    m = Mask(); m.ell(18, 40, 13); m.line(35, 33, 62, 38, 19); m.line(65, 42, 59, 82, 10.5); m.line(70, 42, 76, 82, 10.5)
    m.line(40, 42, 37, 62, 7.5); m.line(30, 91, 94, 91, 6.5)
    return m

def g_smile():
    m = Mask(); m.ell(50, 50, 42); m.ell(35, 40, 5.4, 7, v=0); m.ell(65, 40, 5.4, 7, v=0)
    m.taper([(28, 58), (36, 80), (64, 80), (72, 58)], lambda t: 4.2, v=0)
    return m

def b_skip():    # 往下一段
    m = Mask()
    for x in (22, 54):
        m.line(x, 22, x + 24, 50, 10); m.line(x + 24, 50, x, 78, 10)
    return m

def tap_ring():  # 提示與節奏用的圓圈
    m = Mask(); m.ell(50, 50, 48); m.ell(50, 50, 39, v=0)
    return m

def pill():      # 台詞底條的兩端：圓貼滿到邊，程式拉長中間
    m = Mask(); m.ell(50, 50, 50)
    return m

def dot():
    m = Mask(); m.ell(50, 50, 46)
    return m


def soft_blob():
    # 腳下淡影、蒸氣、火光暈共用的柔邊圓
    n = 128; im = Image.new("L", (n, n), 0); px = im.load()
    for y in range(n):
        for x in range(n):
            d = math.hypot(x - n / 2 + .5, y - n / 2 + .5) / (n / 2); t = max(0.0, 1 - d); px[x, y] = round(255 * t * t * (3 - 2 * t))
    out = Image.new("RGBA", (n, n), (255, 255, 255, 0)); out.putalpha(im); out.save(os.path.join(OUT, "soft_blob.png"))


# 按鈕圖示
def b_leave():   # 站起來的人：腳邊留著剛離開的坐墊
    m = Mask(); m.ell(58, 17, 11)
    m.line(57, 36, 53, 58, 17); m.line(50, 62, 45, 90, 9.5); m.line(57, 62, 64, 76, 9.5); m.line(64, 76, 62, 90, 9.5)
    m.line(60, 38, 75, 52, 8); m.rrect(4, 82, 38, 92, 5)
    return m

def b_settings():
    m = Mask()
    for y, x in ((24, 66), (50, 34), (76, 58)):
        m.line(12, y, 88, y, 7.5); m.ell(x, y, 14, v=0); m.ell(x, y, 10.5)
    return m

def b_gesture():
    m = Mask(); m.rrect(28, 46, 74, 92, 16)
    for x0, y0, x1, y1 in ((33.5, 54, 29, 23), (45, 50, 43, 13), (57, 50, 59, 14), (68.5, 54, 74, 25), (34, 78, 13, 57)):
        m.line(x0, y0, x1, y1, 10)
    return m

def b_draw():    # 這時該做的事：抽一張牌
    m = Mask(); m.rrect(12, 24, 52, 84, 6); m.rrect(18, 30, 46, 78, 3, v=0)
    m.line(74, 80, 74, 34, 10); m.poly([(74, 12), (54, 40), (94, 40)])
    return m


def rounded(w, h, r, fill, border=None, bw=0):
    im = Image.new("RGBA", (w * 2, h * 2), fill[:3] + (0,))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([0, 0, w * 2 - 1, h * 2 - 1], radius=r * 2, fill=(border or fill) + (255,))
    if border:
        d.rounded_rectangle([bw * 2, bw * 2, (w - bw) * 2 - 1, (h - bw) * 2 - 1], radius=(r - bw) * 2, fill=fill + (255,))
    return im.resize((w, h), Image.LANCZOS)


def cards():
    w, h, r = 512, 768, 44
    rounded(w, h, r, CREAM, (0x8C, 0x82, 0x74), 7).save(os.path.join(OUT, "card_face.png"))
    rounded(w, h, r, INK, (0x8C, 0x82, 0x74), 7).save(os.path.join(OUT, "card_face_joker.png"))
    back = rounded(w, h, r, (0xEE, 0xE6, 0xD7), (0x6E, 0x66, 0x5C), 5)   # 一圈淺色邊，暗處也認得出是牌
    inner = rounded(w - 92, h - 92, 26, (0x5B, 0x5F, 0x66))
    d = ImageDraw.Draw(inner)
    for y in range(0, h, 58):
        d.line([(0, y), (w, y)], fill=(0x72, 0x77, 0x7F, 255), width=9)
    mask = rounded(w - 92, h - 92, 26, (255, 255, 255)).split()[3]
    back.paste(inner.convert("RGB"), (46, 46), mask)
    back.save(os.path.join(OUT, "card_back.png"))
    m = Mask(); m.ell(50, 50, 49); m.save("button_disc", (255, 255, 255))


faces = [("1_tomato", tomato), ("2_chili", chili), ("3_pot", pot), ("4_firewood", firewood), ("5_spoon", spoon),
         ("6_fish", fish), ("7_mushroom", mushroom), ("8_tent", tent), ("9_blanket", blanket)]
for n, f in faces:
    f().save("face_" + n, INK)
smoke().save("face_joker", CREAM)
for n, f in (("leave", b_leave), ("settings", b_settings), ("gesture", b_gesture), ("main_draw", b_draw)):
    f().save("btn_" + n, CREAM)
WHITE = (255, 255, 255)
extra = [("g_nod", g_nod), ("g_point", g_point), ("g_give", g_give), ("g_ask", g_ask), ("g_bow", g_bow), ("g_smile", g_smile), ("btn_skip", b_skip), ("q_mark", q_mark), ("tap_ring", tap_ring), ("dot", dot), ("pill", pill)]
for n, f in extra:
    f().save(n, WHITE)
for n, f in (("tomato", tomato), ("chili", chili), ("pot", pot)):   # 鍋上的食譜用，白色才能上色
    f().save("w_" + n, WHITE)
soft_blob()
cards()

# 給 3D 牌用的整張牌面：corner＝手牌（單一角落圖案）、large＝成對與翻牌時的正中大圖
for n in [x for x, _ in faces] + ["joker"]:
    icon = Image.open(os.path.join(OUT, "face_" + n + ".png")); u = 512 / 14.7
    for kind, size, cx, cy in (("corner", 8, 5.2, 5.5), ("large", 10, 7.35, 11)):
        im = Image.open(os.path.join(OUT, "card_face_joker.png" if n == "joker" else "card_face.png")).copy(); s = round(size * u)
        im.alpha_composite(icon.resize((s, s), Image.LANCZOS), (round(cx * u - s / 2), round(cy * u - s / 2)))
        im.save(os.path.join(OUT, "card_%s_%s.png" % (kind, n)))

# 自己檢查用的拼版（放暫存區，不進專案）
if len(sys.argv) > 1:
    names = ["face_" + n for n, _ in faces] + ["face_joker", "btn_leave", "btn_settings", "btn_gesture", "btn_main_draw"] + [n for n, _ in extra]
    rows = (len(names) + 6) // 7
    sheet = Image.new("RGB", (7 * 200, rows * 200 + 330), (90, 90, 95))
    for i, n in enumerate(names):
        bg = CREAM if n.startswith("face_") and n != "face_joker" else INK
        tile = Image.new("RGBA", (184, 184), bg + (255,))
        ic = Image.open(os.path.join(OUT, n + ".png")).resize((160, 160), Image.LANCZOS)
        tile.alpha_composite(ic, (12, 12))
        sheet.paste(tile.convert("RGB"), (8 + (i % 7) * 200, 8 + (i // 7) * 200))
    for i, n in enumerate(("card_face", "card_face_joker", "card_back")):
        c = Image.open(os.path.join(OUT, n + ".png")).resize((200, 300), Image.LANCZOS)
        sheet.paste(c, (20 + i * 230, rows * 200 + 15), c)
    sheet.save(sys.argv[1])
print("ok", len(os.listdir(OUT)))
