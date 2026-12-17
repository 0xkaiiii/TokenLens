"""生成「Token Lens」应用图标：蓝色圆角底 + 白色猫头鹰剪影 + 星光。
参考 magpie 的图标语言（蓝色渐变底、白色动物剪影、少量星光点缀）。
猫头鹰象征洞察与测评，契合「模型测评台」的定位。
"""
import math
import os
from PIL import Image, ImageDraw, ImageFilter

S = 1024
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets")


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


# ---------- 背景：对角蓝色渐变 ----------
bg = Image.new("RGB", (S, S), "#1F4BD8")
top, bottom = (86, 145, 255), (23, 52, 190)
px = bg.load()
for y in range(S):
    for x in range(S):
        t = min(1.0, max(0.0, (x * 0.35 + y * 0.65) / (S - 1)))
        px[x, y] = lerp(top, bottom, t)
bg = bg.convert("RGBA")

mask = Image.new("L", (S, S), 0)
ImageDraw.Draw(mask).rounded_rectangle((0, 0, S - 1, S - 1), radius=228, fill=255)

# 左上柔光
glow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
ImageDraw.Draw(glow).ellipse((-260, -300, 760, 620), fill=(255, 255, 255, 40))
glow = glow.filter(ImageFilter.GaussianBlur(150))
base = Image.alpha_composite(bg, glow)

# ---------- 猫头鹰剪影（作为镂空遮罩） ----------
sil = Image.new("L", (S, S), 0)
d = ImageDraw.Draw(sil)

cx = 512
# 耳羽（左右三角）
d.polygon([(300, 430), (286, 236), (472, 356)], fill=255)
d.polygon([(724, 430), (738, 236), (552, 356)], fill=255)
# 头部 + 身体
d.ellipse((cx - 226, 288, cx + 226, 812), fill=255)
# 两翼收拢（身体两侧的弧）
d.ellipse((cx - 268, 520, cx - 96, 830), fill=255)
d.ellipse((cx + 96, 520, cx + 268, 830), fill=255)

# 眼部镂空
d.ellipse((cx - 168, 402, cx - 30, 540), fill=0)
d.ellipse((cx + 30, 402, cx + 168, 540), fill=0)
# 喙
d.polygon([(cx - 34, 556), (cx + 34, 556), (cx, 626)], fill=0)

white = Image.new("RGBA", (S, S), (255, 255, 255, 255))
art = Image.alpha_composite(base, Image.composite(white, Image.new("RGBA", (S, S), (0, 0, 0, 0)), sil))

# 瞳孔上的小白点（眼神光）
dd = ImageDraw.Draw(art)
for ex in (cx - 99, cx + 99):
    dd.ellipse((ex - 22, 448, ex + 22, 492), fill=(255, 255, 255, 255))

# 星光（右上）
def star(dr, x, y, r, fill):
    pts = []
    for i in range(8):
        a = math.pi / 4 * i - math.pi / 2
        rr = r if i % 2 == 0 else r * 0.32
        pts.append((x + math.cos(a) * rr, y + math.sin(a) * rr))
    dr.polygon(pts, fill=fill)

star(dd, 838, 196, 74, (255, 255, 255, 235))
star(dd, 742, 120, 30, (255, 255, 255, 170))

art.putalpha(mask)

os.makedirs(OUT, exist_ok=True)
art.save(os.path.join(OUT, "tokenlens-1024.png"))
sizes = [(s, s) for s in (16, 24, 32, 48, 64, 128, 256)]
art.resize((256, 256), Image.LANCZOS).save(os.path.join(OUT, "tokenlens.ico"), sizes=sizes)
art.resize((128, 128), Image.LANCZOS).save(os.path.join(OUT, "tokenlens-128.png"))
art.resize((48, 48), Image.LANCZOS).save(os.path.join(OUT, "tokenlens-48.png"))
art.resize((32, 32), Image.LANCZOS).save(os.path.join(OUT, "tokenlens-32.png"))
print("ok ->", OUT)
