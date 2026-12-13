# -*- coding: utf-8 -*-
"""
2006 风格锚图：Windows Mobile 5 / Pocket PC QVGA 240x320 的「老版哔哩」。

用途：
  1. 给人看，确认 2006 的视觉语言（3D 斜面、灰米色 chrome、软键栏、Tahoma 9pt）
  2. 作为 img2img / 参考图，喂给生图模型当风格锚

刻意遵守当年的硬约束：
  · 240x320 @96dpi，16bpp
  · 顶栏 26px（Start 旗 + 居中标题 + 右上 OK/X）
  · 工具栏 22px，16px 图标 + 11px 文字，3D 分隔线
  · 列表行 40px，Tahoma/宋体 12px + 11px，1px 点线分隔
  · 经典 14px 滚动条（带上下箭头）
  · 底部软键栏 26px，左「菜单」右「退出」
  · 所有控件是 Win32 凸/凹斜面，没有圆角、没有投影、没有留白
运行： python gen_2006_anchor.py
"""
import os
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))

# ---- 2006 调色板（Win32 / WM5 默认主题）
FACE      = (236, 233, 216)   # 控件灰米色
FACE_D    = (212, 208, 200)   # 深一档
HILIGHT   = (255, 255, 255)   # 3D 高光
SHADOW    = (128, 128, 128)   # 3D 阴影
DARK      = (64, 64, 64)
TITLE_TOP = (76, 142, 217)
TITLE_BOT = (26, 74, 138)
SEL_BG    = (49, 106, 197)    # 经典选中蓝
TXT       = (0, 0, 0)
TXT_DIM   = (86, 86, 86)
WHITE     = (255, 255, 255)

F_CN = r"C:\Windows\Fonts\simsun.ttc"
F_EN = r"C:\Windows\Fonts\tahoma.ttf"
F_ENB = r"C:\Windows\Fonts\tahomabd.ttf"

SS = 3  # 超采样


class C:
    def __init__(self, w, h):
        self.w, self.h, self.s = w, h, SS
        self.img = Image.new("RGB", (w * SS, h * SS), FACE)
        self.d = ImageDraw.Draw(self.img)
        self._f = {}

    def f(self, size, bold=False, latin=False):
        key = (size, bold, latin)
        if key not in self._f:
            if latin:
                self._f[key] = ImageFont.truetype(F_ENB if bold else F_EN, size * SS)
            else:
                self._f[key] = ImageFont.truetype(F_CN, size * SS)
        return self._f[key]

    def rect(self, x, y, w, h, fill=None, outline=None):
        self.d.rectangle([x * SS, y * SS, (x + w) * SS - 1, (y + h) * SS - 1],
                         fill=fill, outline=outline)

    def line(self, x1, y1, x2, y2, col, w=1):
        self.d.line([x1 * SS, y1 * SS, x2 * SS, y2 * SS], fill=col, width=w * SS)

    def text(self, x, y, s, size, col=TXT, bold=False, latin=False, anchor="lt", maxw=None):
        fo = self.f(size, bold, latin)
        if maxw is not None:
            while s and self.d.textlength(s, font=fo) > maxw * SS:
                s = s[:-1]
        w = self.d.textlength(s, font=fo)
        px = x * SS - (w / 2 if anchor[0] == "c" else w if anchor[0] == "r" else 0)
        asc, desc = fo.getmetrics()
        py = y * SS - ((asc + desc) / 2 if anchor[1] == "m" else 0)
        self.d.text((px, py), s, font=fo, fill=col, anchor="la")
        return w / SS

    # ---- Win32 3D 边框
    def raised(self, x, y, w, h, fill=FACE):
        self.rect(x, y, w, h, fill=fill)
        self.line(x, y, x + w - 1, y, HILIGHT)
        self.line(x, y, x, y + h - 1, HILIGHT)
        self.line(x, y + h - 1, x + w - 1, y + h - 1, SHADOW)
        self.line(x + w - 1, y, x + w - 1, y + h - 1, SHADOW)

    def sunken(self, x, y, w, h, fill=WHITE):
        self.rect(x, y, w, h, fill=fill)
        self.line(x, y, x + w - 1, y, SHADOW)
        self.line(x, y, x, y + h - 1, SHADOW)
        self.line(x, y + h - 1, x + w - 1, y + h - 1, HILIGHT)
        self.line(x + w - 1, y, x + w - 1, y + h - 1, HILIGHT)

    def etche(self, x, y, w, h):  # 分组框/列表外框
        self.rect(x, y, w, h, fill=None, outline=SHADOW)

    def dotted(self, x, y, w, col=(200, 198, 192)):
        for i in range(0, int(w), 2):
            self.d.point([(x + i) * SS, y * SS], fill=col)

    def save(self, path):
        self.img.resize((self.w, self.h), Image.LANCZOS).save(path)
        print("saved", path)


# ---- 16px 工具条图标
def ico_refresh(c, x, y):
    c.d.arc([x * SS, y * SS, (x + 13) * SS, (y + 13) * SS], 40, 320, fill=(20, 70, 40), width=2 * SS)
    c.d.polygon([((x + 10) * SS, (y + 1) * SS), ((x + 14) * SS, (y + 5) * SS),
                 ((x + 8) * SS, (y + 6) * SS)], fill=(20, 70, 40))


def ico_search(c, x, y):
    c.d.ellipse([(x + 1) * SS, (y + 1) * SS, (x + 9) * SS, (y + 9) * SS],
                outline=(40, 40, 120), width=2 * SS)
    c.line(x + 9, y + 9, x + 13, y + 13, (40, 40, 120), 2)


def ico_star(c, x, y):
    import math
    pts = []
    for k in range(10):
        a = -math.pi / 2 + k * math.pi / 5
        r = 6 if k % 2 == 0 else 2.6
        pts.append(((x + 7 + math.cos(a) * r) * SS, (y + 7 + math.sin(a) * r) * SS))
    c.d.polygon(pts, fill=(200, 150, 0))


def ico_down(c, x, y):
    c.line(x + 7, y + 1, x + 7, y + 10, (0, 60, 140), 2)
    c.d.polygon([((x + 4) * SS, (y + 7) * SS), ((x + 10) * SS, (y + 7) * SS),
                 ((x + 7) * SS, (y + 13) * SS)], fill=(0, 60, 140))
    c.line(x + 2, y + 14, x + 12, y + 14, (0, 60, 140), 1)


def ico_grid(c, x, y):
    for dx in (0, 8):
        for dy in (0, 8):
            c.rect(x + dx, y + dy, 6, 6, fill=(70, 70, 140))


def ico_calendar(c, x, y):
    c.rect(x + 1, y + 2, 13, 12, fill=WHITE, outline=(90, 90, 140))
    c.rect(x + 1, y + 2, 13, 3, fill=(150, 60, 60))
    for i in range(3):
        c.line(x + 3 + i * 4, y + 7, x + 3 + i * 4, y + 12, (150, 150, 170), 1)


def ico_person(c, x, y):
    c.d.ellipse([(x + 4) * SS, (y + 1) * SS, (x + 10) * SS, (y + 7) * SS], fill=(40, 90, 160))
    c.d.pieslice([(x + 1) * SS, (y + 7) * SS, (x + 13) * SS, (y + 16) * SS], 180, 360, fill=(40, 90, 160))


def ico_menu(c, x, y):
    c.rect(x + 1, y + 2, 12, 12, fill=WHITE, outline=(90, 90, 90))
    for k in range(3):
        c.line(x + 3, y + 5 + k * 3, x + 11, y + 5 + k * 3, (40, 40, 40), 1)


def ico_close(c, x, y):
    c.line(x + 3, y + 4, x + 11, y + 12, (140, 30, 30), 2)
    c.line(x + 11, y + 4, x + 3, y + 12, (140, 30, 30), 2)


# ---- 主图
def draw():
    W, H = 240, 320
    c = C(W, H)

    # ================= 顶栏 26px
    for i in range(26):
        t = i / 25
        col = tuple(int(TITLE_TOP[k] + (TITLE_BOT[k] - TITLE_TOP[k]) * t) for k in range(3))
        c.line(0, i, W, i, col)
    c.line(0, 25, W, 25, (10, 34, 66), 1)

    # Start 旗（四色）
    fx, fy = 5, 7
    c.rect(fx, fy, 6, 5, fill=(216, 59, 59))
    c.rect(fx + 6, fy, 6, 5, fill=(76, 175, 80))
    c.rect(fx, fy + 6, 6, 5, fill=(60, 120, 216))
    c.rect(fx + 6, fy + 6, 6, 5, fill=(240, 200, 60))

    c.text(W / 2, 6, "老版哔哩", 12, WHITE, bold=True, anchor="ct")

    # 右侧：信号 + 电池 + OK(X)
    c.rect(W - 44, 12, 9, 9, fill=WHITE, outline=(10, 34, 66))
    for k, hh in enumerate((3, 5, 7, 9)):
        c.rect(W - 43 + k * 2, 21 - hh, 1, hh, fill=(20, 60, 110))
    c.rect(W - 31, 11, 14, 8, fill=WHITE, outline=(10, 34, 66))
    c.rect(W - 30, 12, 9, 6, fill=(70, 160, 70))
    c.rect(W - 17, 13, 2, 4, fill=(10, 34, 66))
    # OK 按钮
    c.raised(W - 16, 4, 13, 13)
    c.text(W - 9.5, 5, "X", 9, TXT, bold=True, latin=True, anchor="ct")

    # ================= 工具栏 22px
    tb_y = 26
    c.rect(0, tb_y, W, 22, fill=FACE)
    c.line(0, tb_y + 21, W, tb_y + 21, SHADOW)
    c.line(0, tb_y + 20, W, tb_y + 20, HILIGHT)

    items = [("刷新", ico_refresh), ("搜索", ico_search), ("收藏", ico_star), ("下载", ico_down)]
    x = 4
    for name, fn in items:
        c.raised(x, tb_y + 2, 52, 18)
        fn(c, x + 4, tb_y + 4)
        c.text(x + 24, tb_y + 5, name, 11, TXT)
        x += 55
    # 分隔线
    c.line(x + 2, tb_y + 4, x + 2, tb_y + 18, SHADOW)
    c.line(x + 3, tb_y + 4, x + 3, tb_y + 18, HILIGHT)

    # ================= 分类条 24px
    fb_y = 48
    c.rect(0, fb_y, W, 24, fill=FACE)
    c.text(6, fb_y + 6, "分区", 11, TXT)
    c.sunken(34, fb_y + 3, 96, 18, WHITE)
    c.text(38, fb_y + 6, "全部视频", 11, TXT)
    # 下拉箭头按钮
    c.raised(130, fb_y + 3, 18, 18)
    c.d.polygon([((134) * SS, (fb_y + 10) * SS), ((144) * SS, (fb_y + 10) * SS),
                 ((139) * SS, (fb_y + 15) * SS)], fill=(30, 30, 30))
    c.text(152, fb_y + 6, "共 1,204 条", 11, TXT_DIM)

    # ================= 列表
    list_y = 72
    list_h = 294 - list_y
    c.rect(0, list_y, W, list_h, fill=WHITE)

    rows = [
        ("【MAD】凉宫春日的忧郁 OP 完整版", "UP: 凉宫制作组  128,432 次播放", "12:34", True),
        ("Windows Mobile 5 上跑 NES 模拟器", "UP: 掌机研究所  42,110 次播放", "08:20", False),
        ("2006 年 B 站首页长什么样", "UP: 考古组  9,876 次播放", "15:02", False),
        ("【MMD】初音未来 测试动画 v1", "UP: MMD 搬运  23,600 次播放", "03:47", False),
        ("1GHz 单核跑 480P 是什么体验", "UP: 极客老王  310,204 次播放", "21:15", False),
        ("用 PXA270 播放 H.264 硬解测试", "UP: 硬件宅  5,102 次播放", "06:11", False),
    ]
    y = list_y
    for i, (title, sub, dur, sel) in enumerate(rows):
        if y + 40 > 294:
            break
        if sel:
            c.rect(0, y, W - 14, 40, fill=SEL_BG)
        c.text(6, y + 5, title, 12, WHITE if sel else TXT, maxw=186)
        c.text(W - 20, y + 6, dur, 11, WHITE if sel else TXT_DIM, anchor="rt")
        c.text(6, y + 23, sub, 11, (220, 228, 245) if sel else TXT_DIM, maxw=214)
        c.dotted(6, y + 39, W - 20, (190, 190, 200) if not sel else SEL_BG)
        y += 40

    # 末尾提示
    c.text(W / 2 - 7, y + 8, "载入更多…", 11, TXT_DIM, anchor="ct")

    # ================= 滚动条 14px
    sb_x = W - 14
    c.rect(sb_x, list_y, 14, list_h, fill=(240, 240, 240))
    c.sunken(sb_x, list_y, 14, list_h, (240, 240, 240))
    # 上下箭头
    c.raised(sb_x + 1, list_y + 1, 12, 12, FACE)
    c.d.polygon([((sb_x + 4) * SS, (list_y + 9) * SS), ((sb_x + 10) * SS, (list_y + 9) * SS),
                 ((sb_x + 7) * SS, (list_y + 4) * SS)], fill=(40, 40, 40))
    c.raised(sb_x + 1, list_y + list_h - 13, 12, 12, FACE)
    c.d.polygon([((sb_x + 4) * SS, (list_y + list_h - 9) * SS),
                 ((sb_x + 10) * SS, (list_y + list_h - 9) * SS),
                 ((sb_x + 7) * SS, (list_y + list_h - 4) * SS)], fill=(40, 40, 40))
    # 滑块
    c.raised(sb_x + 1, list_y + 16, 12, 64, (200, 200, 200))

    # ================= 软键栏 26px
    sk_y = 294
    for i in range(26):
        t = i / 25
        col = tuple(int(212 + (176 - 212) * t) for _ in range(3))
        c.line(0, sk_y + i, W, sk_y + i, (col[0], col[1], col[2] - 6))
    c.line(0, sk_y, W, sk_y, HILIGHT)
    c.line(0, sk_y + 25, W, sk_y + 25, (120, 120, 120))
    ico_menu(c, 4, sk_y + 5)
    c.text(22, sk_y + 7, "菜单", 11, TXT, bold=True)
    c.text(W - 20, sk_y + 7, "退出", 11, TXT, bold=True, anchor="rt")
    ico_close(c, W - 18, sk_y + 6)

    out = os.path.join(HERE, "08_anchor_2006_240x320.png")
    c.save(out)

    # 2 倍最近邻，模拟当年杂志上的放大截图，给生图模型当参考更"有味道"
    im = Image.open(out)
    im.resize((W * 2, H * 2), Image.NEAREST).save(
        os.path.join(HERE, "08_anchor_2006_240x320_x2.png"))
    print("saved x2")


if __name__ == "__main__":
    draw()
