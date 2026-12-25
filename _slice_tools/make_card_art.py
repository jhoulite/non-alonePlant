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
    m = Mask(); m.ell(50, 56, 39)
    m.star(50, 22, 24, 11, v=0); m.star(50, 20, 18, 7.5)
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
    m = Mask()
    for (x0, y0, x1, y1) in ((16, 82, 82, 20), (84, 82, 18, 20)):
        m.line(x0, y0, x1, y1, 21)
    for cx, cy in ((82, 20), (18, 20)):
        m.ell(cx, cy, 12.5); m.ell(cx, cy, 8.2, v=0); m.ell(cx, cy, 4.6)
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
    m = Mask()
    m.rrect(14, 10, 86, 76, 2)
    s = Mask()
    s.line(22 - 20, 92, 22 + 52, -8, 8.5, cap=False); s.line(48 - 20, 92, 48 + 52, -8, 8.5, cap=False)
    m.im = ImageChops.subtract(m.im, s.im); m.d = ImageDraw.Draw(m.im)
    m.rrect(14, 70, 86, 77, 0)
    for i in range(7):
        x = 14 + i * (72 - 6.6) / 6
        m.rrect(x, 75, x + 6.6, 91, 1)
    return m

def smoke():
    # 空洞做成順著煙走的長縫；圓洞會被看成眼睛
    curve = [(44, 82), (8, 54), (96, 46), (52, 4)]
    m = Mask()
    m.taper(curve, lambda t: 14 * (1 - t) ** 0.85 + 1.0 + 3.0 * math.exp(-((t - 0.45) / 0.2) ** 2))
    def at(t):
        u = 1 - t
        return tuple(u**3 * curve[0][k] + 3*u*u*t * curve[1][k] + 3*u*t*t * curve[2][k] + t**3 * curve[3][k] for k in (0, 1))
    for i in range(161):
        t = 0.28 + 0.36 * i / 160
        x, y = at(t)
        m.ell(x, y, 3.6 * math.sin(math.pi * i / 160) ** 0.7 + 0.05, v=0)
    return m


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
    back = rounded(w, h, r, (0xD8, 0xCF, 0xC0), (0x6E, 0x66, 0x5C), 7)
    inner = rounded(w - 76, h - 76, 26, (0x5B, 0x5F, 0x66))
    d = ImageDraw.Draw(inner)
    for y in range(0, h, 58):
        d.line([(0, y), (w, y)], fill=(0x72, 0x77, 0x7F, 255), width=9)
    mask = rounded(w - 76, h - 76, 26, (255, 255, 255)).split()[3]
    back.paste(inner.convert("RGB"), (38, 38), mask)
    back.save(os.path.join(OUT, "card_back.png"))
    m = Mask(); m.ell(50, 50, 49); m.save("button_disc", (255, 255, 255))


faces = [("1_tomato", tomato), ("2_chili", chili), ("3_pot", pot), ("4_firewood", firewood), ("5_spoon", spoon),
         ("6_fish", fish), ("7_mushroom", mushroom), ("8_tent", tent), ("9_blanket", blanket)]
for n, f in faces:
    f().save("face_" + n, INK)
smoke().save("face_joker", CREAM)
for n, f in (("leave", b_leave), ("settings", b_settings), ("gesture", b_gesture), ("main_draw", b_draw)):
    f().save("btn_" + n, CREAM)
cards()

# 自己檢查用的拼版（放暫存區，不進專案）
if len(sys.argv) > 1:
    names = ["face_" + n for n, _ in faces] + ["face_joker", "btn_leave", "btn_settings", "btn_gesture", "btn_main_draw"]
    sheet = Image.new("RGB", (7 * 200, 2 * 200 + 330), (90, 90, 95))
    for i, n in enumerate(names):
        bg = CREAM if n.startswith("face_") and n != "face_joker" else INK
        tile = Image.new("RGBA", (184, 184), bg + (255,))
        ic = Image.open(os.path.join(OUT, n + ".png")).resize((160, 160), Image.LANCZOS)
        tile.alpha_composite(ic, (12, 12))
        sheet.paste(tile.convert("RGB"), (8 + (i % 7) * 200, 8 + (i // 7) * 200))
    for i, n in enumerate(("card_face", "card_face_joker", "card_back")):
        c = Image.open(os.path.join(OUT, n + ".png")).resize((200, 300), Image.LANCZOS)
        sheet.paste(c, (20 + i * 230, 415), c)
    sheet.save(sys.argv[1])
print("ok", len(os.listdir(OUT)))
