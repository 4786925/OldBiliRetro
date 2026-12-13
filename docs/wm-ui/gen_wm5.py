# -*- coding: utf-8 -*-
"""
OldBiliWM · 2006 风格 UI —— 最终版生成器

设计基准：240x320 @96dpi（k=1）
放大规则：k=2 → 480x640 / 480x800，所有固定元素严格 2 倍，多出来的高度全部给列表
风格：Windows Mobile 5 / Win32 GDI，1px 3D 斜面，灰米色 chrome，白底列表
列表不放封面（2006 年 GPRS 按流量计费），只用 16x16 类型图标

运行： python gen_wm5.py
"""
import math
import os
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "final")

FACE     = (236, 233, 216)
HILIGHT  = (255, 255, 255)
SHADOW   = (128, 128, 128)
T1, T2, T3 = (90, 155, 224), (46, 107, 192), (23, 74, 145)
SEL      = (49, 106, 197)
SEL_SUB  = (220, 232, 252)
FOCUS    = (255, 255, 0)
TXT      = (0, 0, 0)
TXT_DIM  = (102, 102, 102)
WHITE    = (255, 255, 255)

F_CN  = r"C:\Windows\Fonts\simsun.ttc"
F_EN  = r"C:\Windows\Fonts\tahoma.ttf"
F_ENB = r"C:\Windows\Fonts\tahomabd.ttf"

SS = 3


class C:
    def __init__(self, w, h, k):
        self.w, self.h, self.k = w, h, k
        self.s = SS
        self.img = Image.new("RGB", (w * SS, h * SS), FACE)
        self.d = ImageDraw.Draw(self.img)
        self._f = {}

    def f(self, size, bold=False, latin=False):
        key = (size, bold, latin)
        if key not in self._f:
            if latin:
                self._f[key] = ImageFont.truetype(F_ENB if bold else F_EN, int(size * SS))
            else:
                self._f[key] = ImageFont.truetype(F_CN, int(size * SS))
        return self._f[key]

    def rect(self, x, y, w, h, fill=None, outline=None):
        self.d.rectangle([x * SS, y * SS, (x + w) * SS - 1, (y + h) * SS - 1],
                         fill=fill, outline=outline)

    def line(self, x1, y1, x2, y2, col, w=1):
        self.d.line([x1 * SS, y1 * SS, x2 * SS, y2 * SS], fill=col, width=max(1, int(w * SS)))

    def text(self, x, y, s, size, col=TXT, bold=False, latin=False, anchor="lt", maxw=None):
        fo = self.f(size, bold, latin)
        if maxw is not None:
            while s and self.d.textlength(s, font=fo) > maxw * SS:
                s = s[:-1]
        tw = self.d.textlength(s, font=fo)
        px = x * SS - (tw / 2 if anchor[0] == "c" else tw if anchor[0] == "r" else 0)
        asc, desc = fo.getmetrics()
        py = y * SS - ((asc + desc) / 2 if anchor[1] == "m" else 0)
        self.d.text((px, py), s, font=fo, fill=col, anchor="la")
        return tw / SS

    def wrap(self, s, size, maxw, maxlines=3, col=TXT):
        fo = self.f(size)
        lines, cur = [], ""
        for ch in s:
            if self.d.textlength(cur + ch, font=fo) <= maxw * SS:
                cur += ch
            else:
                lines.append(cur)
                cur = ch
                if len(lines) == maxlines:
                    break
        if len(lines) < maxlines:
            lines.append(cur)
        return lines

    # ---- Win32 3D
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

    def checkbox(self, x, y, on=False, sz=13):
        self.sunken(x, y, sz, sz, WHITE)
        if on:
            self.line(x + 3, y + sz / 2, x + sz / 2 - 1, y + sz - 4, (20, 20, 20), 2)
            self.line(x + sz / 2 - 1, y + sz - 4, x + sz - 3, y + 3, (20, 20, 20), 2)

    def dotted(self, x, y, w, col=(150, 150, 150), step=2):
        for i in range(0, int(w), step):
            self.d.rectangle([(x + i) * SS, y * SS, (x + i) * SS + SS // 2, y * SS + SS // 2 - 1], fill=col)

    def focus_rect(self, x, y, w, h):
        for i in range(0, int(w) - 1, 2):
            self.d.rectangle([(x + i) * SS, y * SS, (x + i + 1) * SS - 1, y * SS + SS - 1], fill=FOCUS)
            self.d.rectangle([(x + i) * SS, (y + h - 1) * SS,
                              (x + i + 1) * SS - 1, (y + h) * SS - 1], fill=FOCUS)
        for j in range(0, int(h) - 1, 2):
            self.d.rectangle([x * SS, (y + j) * SS, x * SS + SS - 1, (y + j + 1) * SS - 1], fill=FOCUS)
            self.d.rectangle([(x + w - 1) * SS, (y + j) * SS,
                              (x + w) * SS - 1, (y + j + 1) * SS - 1], fill=FOCUS)

    def save(self, path):
        self.img.resize((self.w, self.h), Image.LANCZOS).save(path)
        print("saved", os.path.basename(path), f"{self.w}x{self.h}")


# ---------------- 16x16 图标
def ic_star(c, x, y, k, col=(220, 170, 0)):
    pts = [((x + 8 + math.cos(-math.pi / 2 + i * math.pi / 5) * (7 if i % 2 == 0 else 3)) * c.s,
            (y + 8 + math.sin(-math.pi / 2 + i * math.pi / 5) * (7 if i % 2 == 0 else 3)) * c.s)
           for i in range(10)]
    c.d.polygon(pts, fill=col)


def ic_chart(c, x, y, k):
    for i, hh in enumerate((5, 9, 12)):
        c.rect(x + 2 + i * 4, y + 14 - hh, 3, hh, fill=(60, 110, 190) if i % 2 == 0 else (200, 90, 60))


def ic_folder(c, x, y, k):
    c.rect(x + 2, y + 5, 12, 9, fill=(240, 210, 130), outline=(140, 110, 40))
    c.rect(x + 2, y + 3, 6, 3, fill=(240, 210, 130), outline=(140, 110, 40))


def ic_mag(c, x, y, k):
    c.d.ellipse([(x + 2) * c.s, (y + 2) * c.s, (x + 11) * c.s, (y + 11) * c.s],
                outline=(40, 60, 120), width=max(1, int(1.6 * c.s)))
    c.line(x + 11, y + 11, x + 14, y + 14, (40, 60, 120), 2)


def ic_refresh(c, x, y, k):
    c.d.arc([(x + 2) * c.s, (y + 2) * c.s, (x + 13) * c.s, (y + 13) * c.s],
            30, 320, fill=(30, 110, 60), width=max(1, int(1.8 * c.s)))
    c.d.polygon([((x + 10) * c.s, (y + 1) * c.s), ((x + 15) * c.s, (y + 5) * c.s),
                 ((x + 9) * c.s, (y + 6) * c.s)], fill=(30, 110, 60))


def ic_video(c, x, y, k, sel=False):
    c.rect(x + 2, y + 2, 13, 11, fill=(70, 100, 150) if not sel else (26, 56, 104),
           outline=(30, 30, 30))
    c.d.polygon([((x + 6) * c.s, (y + 5) * c.s), ((x + 6) * c.s, (y + 10) * c.s),
                 ((x + 11) * c.s, (y + 7.5) * c.s)], fill=(250, 250, 250))


def ic_menu(c, x, y, k):
    c.rect(x + 2, y + 2, 12, 12, fill=WHITE, outline=(90, 90, 90))
    for i in range(3):
        c.line(x + 4, y + 5 + i * 3, x + 12, y + 5 + i * 3, (40, 40, 40), 1)


def ic_x(c, x, y, k, col=(150, 30, 30)):
    c.line(x + 4, y + 4, x + 12, y + 12, col, 2)
    c.line(x + 12, y + 4, x + 4, y + 12, col, 2)


def ic_back(c, x, y, k):
    c.d.polygon([((x + 4) * c.s, (y + 8) * c.s), ((x + 12) * c.s, (y + 3) * c.s),
                 ((x + 12) * c.s, (y + 13) * c.s)], fill=(20, 70, 140))
    c.rect(x + 11, y + 3, 3, 10, fill=(20, 70, 140))


def ic_play(c, x, y, k):
    c.d.polygon([((x + 4) * c.s, (y + 3) * c.s), ((x + 4) * c.s, (y + 13) * c.s),
                 ((x + 13) * c.s, (y + 8) * c.s)], fill=(30, 110, 50))


def ic_down(c, x, y, k):
    c.line(x + 8, y + 2, x + 8, y + 11, (20, 70, 140), 2)
    c.d.polygon([((x + 4) * c.s, (y + 8) * c.s), ((x + 12) * c.s, (y + 8) * c.s),
                 ((x + 8) * c.s, (y + 14) * c.s)], fill=(20, 70, 140))
    c.line(x + 3, y + 15, x + 13, y + 15, (20, 70, 140), 1)


def ic_signal(c, x, y, k):
    for i in range(4):
        hh = 3 + i * 2
        c.rect(x + i * 3, y + 12 - hh, 2, hh, fill=(255, 255, 255) if i < 3 else (190, 190, 190))


def ic_batt(c, x, y, k):
    c.rect(x, y + 3, 15, 8, fill=WHITE, outline=(10, 34, 66))
    c.rect(x + 1, y + 4, 9, 6, fill=(90, 190, 90))
    c.rect(x + 16, y + 5, 2, 4, fill=(10, 34, 66))


# ---------------- 窗体
def chrome(c, k, W, H, title, soft_left="菜单(M)", soft_right="完成",
           toolbar=None, filter_text=None):
    th, tbh, fh, sk = 26 * k, 22 * k, 22 * k, 26 * k

    for i in range(th):
        t = i / max(1, th - 1)
        if t < .5:
            u = t / .5
            col = tuple(int(T1[j] + (T2[j] - T1[j]) * u) for j in range(3))
        else:
            u = (t - .5) / .5
            col = tuple(int(T2[j] + (T3[j] - T2[j]) * u) for j in range(3))
        c.line(0, i, W, i, col)
    c.line(0, th - 1, W, th - 1, (12, 40, 78), 1)

    fx, fy, q = 3 * k, 5 * k, 8 * k
    c.rect(fx, fy, q, q, fill=(216, 59, 59))
    c.rect(fx + q, fy, q, q, fill=(76, 175, 80))
    c.rect(fx, fy + q, q, q, fill=(60, 120, 216))
    c.rect(fx + q, fy + q, q, q, fill=(240, 200, 60))

    c.text(W / 2, th / 2, title, 12 * k, WHITE, bold=True, anchor="cm", maxw=W - 150 * k)

    okw, okh = 20 * k, 18 * k
    okx, oky = W - okw - 3 * k, 4 * k
    ic_batt(c, okx - 22 * k, 7 * k, k)
    ic_signal(c, okx - 38 * k, 6 * k, k)
    c.raised(okx, oky, okw, okh)
    c.text(okx + okw / 2, oky + okh / 2, "X", 10 * k, TXT, bold=True, latin=True, anchor="cm")

    y = th
    if toolbar:
        c.rect(0, y, W, tbh, fill=FACE)
        c.line(0, y + tbh - 1, W, y + tbh - 1, SHADOW)
        c.line(0, y + tbh - 2, W, y + tbh - 2, HILIGHT)
        n = len(toolbar)
        bw = (W - 2 * k) // n
        for i, (name, fn) in enumerate(toolbar):
            bx = k + i * bw
            active = (i == 0 and name.startswith("*"))
            label = name.lstrip("*")
            c.raised(bx, y + 1 * k, bw - 1, tbh - 4 * k,
                     fill=(245, 244, 234) if active else FACE)
            if active:
                c.line(bx, y + 1 * k, bx + bw - 2, y + 1 * k, SHADOW)
                c.line(bx, y + 1 * k, bx, y + tbh - 4 * k, SHADOW)
            fn(c, bx + 3 * k, y + 3 * k, k)
            c.text(bx + 21 * k, y + 5 * k, label, 11 * k, TXT, maxw=bw - 24 * k)
        y += tbh

    if filter_text is not None:
        c.rect(0, y, W, fh, fill=FACE)
        c.line(0, y + fh - 1, W, y + fh - 1, (172, 168, 153))
        c.text(3 * k, y + 5 * k, "分区:", 12 * k, TXT)
        cw = W - 42 * k - 21 * k
        c.sunken(42 * k, y + 2 * k, cw, 18 * k, WHITE)
        c.text(46 * k, y + 5 * k, filter_text, 12 * k, TXT, maxw=cw - 26 * k)
        dbx = 43 * k + cw
        c.raised(dbx, y + 2 * k, 18 * k, 18 * k)
        c.d.polygon([((dbx + 5 * k) * c.s, (y + 9 * k) * c.s),
                     ((dbx + 13 * k) * c.s, (y + 9 * k) * c.s),
                     ((dbx + 9 * k) * c.s, (y + 14 * k) * c.s)], fill=(20, 20, 20))
        y += fh

    sy = H - sk
    for i in range(sk):
        t = i / max(1, sk - 1)
        v = int(212 + (188 - 212) * t)
        c.line(0, sy + i, W, sy + i, (v, v, v - 6))
    c.line(0, sy, W, sy, HILIGHT)
    c.line(0, sy + 1, W, sy + 1, (200, 196, 182))
    ic_menu(c, 3 * k, sy + 5 * k, k)
    c.text(21 * k, sy + 7 * k, soft_left, 12 * k, TXT, bold=True)
    c.text(W - 20 * k, sy + 7 * k, soft_right, 12 * k, TXT, bold=True, anchor="rt")
    ic_x(c, W - 18 * k, sy + 6 * k, k)
    c.line(W / 2, sy + 4 * k, W / 2, sy + sk - 4 * k, (160, 156, 142), 1)

    return y, sk


def vscroll(c, k, x, y, h, thumb=52, pos=16):
    w = 14 * k
    c.sunken(x, y, w, h, (245, 244, 234))
    for yy in range(int(y) + 14 * k, int(y + h) - 14 * k, 2):
        for xx in range(0, w - 2, 2):
            c.rect(x + 1 + xx, yy, 1, 1, fill=(255, 255, 255))
    c.raised(x + 1 * k, y + 1 * k, w - 2 * k, 12 * k)
    c.d.polygon([((x + 4 * k) * c.s, (y + 9 * k) * c.s), ((x + 10 * k) * c.s, (y + 9 * k) * c.s),
                 ((x + 7 * k) * c.s, (y + 5 * k) * c.s)], fill=(40, 40, 40))
    by = y + h - 13 * k
    c.raised(x + 1 * k, by, w - 2 * k, 12 * k)
    c.d.polygon([((x + 4 * k) * c.s, (by + 4 * k) * c.s), ((x + 10 * k) * c.s, (by + 4 * k) * c.s),
                 ((x + 7 * k) * c.s, (by + 8 * k) * c.s)], fill=(40, 40, 40))
    c.raised(x + 1 * k, y + pos * k, w - 2 * k, thumb * k, (200, 200, 196))


# ---------------- 首页
ITEMS = [
    ("【东方】Bad Apple!! 影子绘PV (完整版)", "UP:あにら　14.2万　03:39"),
    ("【技术宅】用 Windows Mobile 5 看 FLV 视频", "UP:极客老王　8,420　06:15"),
    ("金坷垃三人组原版高清修复 (鬼畜调教)", "UP:荼蘼　9.6万　02:18"),
    ("【VOCALOID】初音未来 - 甩葱歌 (Ievan Polkka)", "UP:Automata　23.1万　02:27"),
    ("2006年秋番新番导视与吐槽合集", "UP:动漫前线　4,109　11:42"),
    ("【MV】届かない恋 动画版 (白色相簿2)", "UP:冬马党　6,730　04:58"),
    ("怀旧游戏实况：红色警戒 2 共和国之辉", "UP:老游戏玩家　3.1万　12:45"),
    ("经典 Flash 动画合集 2004-2006", "UP:Flash小站　1.9万　06:20"),
    ("用 PXA270 播放 H.264 硬解测试", "UP:硬件宅　5,102　06:11"),
    ("【MAD】凉宫春日的忧郁 OP 完整版", "UP:凉宫制作组　12.8万　04:32"),
]

BAR = [("*推荐", ic_star), ("排行", ic_chart), ("分区", ic_folder),
       ("搜索", ic_mag), ("刷新", ic_refresh)]


def home(W, H, k, out):
    c = C(W, H, k)
    top, sk = chrome(c, k, W, H, "老版哔哩", "菜单(M)", "退出(X)",
                     toolbar=BAR, filter_text="全部推荐（综合）")
    list_h = H - top - sk
    lw = W - 14 * k
    row = 37 * k
    c.rect(0, top, lw, list_h, fill=WHITE)

    n = int(list_h // row)
    y = top
    for i in range(n):
        title, sub = ITEMS[i % len(ITEMS)]
        sel = (i == 0)
        if sel:
            c.rect(0, y, lw, row, fill=SEL)
        ic_video(c, 4 * k, y + (row - 16 * k) / 2, k, sel)
        c.text(24 * k, y + 4 * k, title, 12 * k, WHITE if sel else TXT, maxw=lw - 30 * k)
        c.text(24 * k, y + 20 * k, sub, 11 * k, SEL_SUB if sel else TXT_DIM, maxw=lw - 30 * k)
        if not sel:
            c.dotted(24 * k, y + row - 1, lw - 26 * k, (180, 180, 180))
        y += row
    c.focus_rect(1 * k, top + 1 * k, lw - 2 * k, row - 2 * k)
    vscroll(c, k, lw, top, list_h, 52, 16)
    c.save(out)


# ---------------- 详情
def detail(W, H, k, out):
    c = C(W, H, k)
    top, sk = chrome(c, k, W, H, "视频详情", "菜单(M)", "返回",
                     toolbar=[("返回", ic_back), ("播放", ic_play), ("收藏", ic_star), ("下载", ic_down)])
    lw = W - 14 * k
    bottom = H - sk
    c.rect(0, top, W, bottom - top, fill=WHITE)

    y = top + 4 * k
    for ln in c.wrap("【4K修复】孤独摇滚 第1话 那个乐队！", 12 * k, lw - 8 * k, 2):
        c.text(4 * k, y, ln, 12 * k, TXT, bold=True)
        y += 16 * k
    c.text(4 * k, y, "波奇酱Official　2006-08-12　128.4万播放", 11 * k, TXT_DIM, maxw=lw - 8 * k)
    y += 16 * k
    c.dotted(4 * k, y, lw - 8 * k)
    y += 6 * k

    # 分P
    c.text(4 * k, y, "分P（共 12 个）", 11 * k, TXT, bold=True)
    y += 16 * k
    for i, (name, dur) in enumerate([("P1  那个乐队", "12:34"), ("P2  明天也要打工", "12:31"),
                                     ("P3  三人的放学后", "12:28")]):
        if i == 0:
            c.rect(0, y, lw, 24 * k, fill=SEL)
            c.focus_rect(1 * k, y, lw - 2 * k, 24 * k)
            c.text(6 * k, y + 5 * k, name, 12 * k, WHITE)
            c.text(lw - 6 * k, y + 6 * k, dur, 11 * k, SEL_SUB, anchor="rt")
        else:
            c.text(6 * k, y + 5 * k, name, 12 * k, TXT)
            c.text(lw - 6 * k, y + 6 * k, dur, 11 * k, TXT_DIM, anchor="rt")
            c.dotted(6 * k, y + 23 * k, lw - 12 * k, (190, 190, 190))
        y += 24 * k

    y += 4 * k
    c.text(4 * k, y, "全部 12 个分P", 11 * k, (20, 70, 140))
    y += 16 * k
    c.dotted(4 * k, y, lw - 8 * k)
    y += 6 * k

    # 简介
    c.text(4 * k, y, "简介", 11 * k, TXT, bold=True)
    y += 15 * k
    for ln in c.wrap("本作是 2022 年播出的动画，这里是 2006 年穿越过来的介绍文字。"
                     "孤独摇滚，讲述后藤一里一个人也要摇滚下去的故事。",
                     11 * k, lw - 8 * k, 5):
        c.text(4 * k, y, ln, 11 * k, (40, 40, 40))
        y += 13 * k
    vscroll(c, k, lw, top, bottom - top, 60, 10)
    c.save(out)


# ---------------- 登录
def login(W, H, k, out):
    c = C(W, H, k)
    top, sk = chrome(c, k, W, H, "登录", "菜单(M)", "取消")
    c.rect(0, top, W, H - sk - top, fill=WHITE)

    y = top + 10 * k
    c.text(W / 2, y, "登录老版哔哩", 12 * k, TXT, bold=True, anchor="ct")
    y += 22 * k
    for ln in c.wrap("登录状态存在数据目录，换机不丢登录。", 11 * k, W - 20 * k, 2):
        c.text(W / 2, y, ln, 11 * k, TXT_DIM, anchor="ct")
        y += 13 * k

    y += 14 * k
    for label in ("扫码登录", "账号密码", "导入 Cookie"):
        c.raised(20 * k, y, 120 * k, 24 * k)
        c.text(80 * k, y + 12 * k, label, 12 * k, TXT, anchor="cm")
        y += 30 * k

    y += 10 * k
    c.dotted(8 * k, y, W - 16 * k)
    y += 6 * k
    c.text(8 * k, y, r"数据目录：", 11 * k, TXT_DIM)
    y += 13 * k
    c.text(8 * k, y, r"\Storage Card\OldBiliWM\data", 11 * k, (20, 70, 140), maxw=W - 16 * k)
    c.save(out)


# ---------------- 设置
def settings(W, H, k, out):
    c = C(W, H, k)
    top, sk = chrome(c, k, W, H, "设置", "菜单(M)", "完成")
    c.rect(0, top, W, H - sk - top, fill=WHITE)
    lw = W - 10 * k
    y = top + 6 * k

    def group(label):
        nonlocal y
        c.rect(0, y, W, 16 * k, fill=(212, 208, 200))
        c.text(4 * k, y + 3 * k, label, 11 * k, TXT, bold=True)
        y += 20 * k

    def row(label, kind="check", on=True, value=""):
        nonlocal y
        c.text(12 * k, y + 4 * k, label, 12 * k, TXT)
        if kind == "check":
            c.checkbox(W - 23 * k, y + 3 * k, on, 13 * k)
        elif kind == "combo":
            c.sunken(W - 64 * k, y + 2 * k, 40 * k, 16 * k, WHITE)
            c.text(W - 61 * k, y + 5 * k, value, 11 * k, TXT)
            c.raised(W - 23 * k, y + 2 * k, 16 * k, 16 * k)
            c.d.polygon([((W - 19 * k) * c.s, (y + 8 * k) * c.s), ((W - 11 * k) * c.s, (y + 8 * k) * c.s),
                         ((W - 15 * k) * c.s, (y + 13 * k) * c.s)], fill=(20, 20, 20))
        elif kind == "button":
            c.raised(W - 52 * k, y + 2 * k, 44 * k, 16 * k)
            c.text(W - 30 * k, y + 10 * k, "浏览…", 11 * k, TXT, anchor="cm")
        elif kind == "text":
            c.text(W - 6 * k, y + 4 * k, value, 11 * k, TXT_DIM, anchor="rt")
        y += 21 * k

    group("播放")
    row("默认清晰度", "combo", value="480P")
    row("硬解优先", "check", True)
    row("自动续播上次进度", "check", True)
    y += 2 * k
    group("数据（便携）")
    row("数据目录", "button")
    c.text(12 * k, y - 2 * k, r"\Storage Card\OldBiliWM\data", 11 * k, TXT_DIM, maxw=W - 16 * k)
    y += 11 * k
    row("缓存占用", "combo", value="128 MB")
    row("随卡迁移（不写注册表）", "check", True)
    y += 2 * k
    group("关于")
    row("版本", "text", value="0.1.0")
    c.save(out)


# ---------------- 播放器（横屏，逻辑 400x240）
def player(W, H, k, out):
    c = C(W, H, k)
    th, sk = 26 * k, 62 * k
    for i in range(th):
        t = i / max(1, th - 1)
        col = tuple(int(T1[j] + (T3[j] - T1[j]) * t) for j in range(3))
        c.line(0, i, W, i, col)
    c.text(6 * k, th / 2, "P1 那个乐队 · 480P", 12 * k, WHITE, bold=True, anchor="lm")
    okw, okh = 20 * k, 18 * k
    c.raised(W - okw - 3 * k, 4 * k, okw, okh)
    c.text(W - okw / 2 - 3 * k, 4 * k + okh / 2, "X", 10 * k, TXT, bold=True, latin=True, anchor="cm")

    vy, vh = th, H - th - sk
    c.rect(0, vy, W, vh, fill=(10, 12, 18))
    for i in range(vh):
        t = i / max(1, vh)
        c.line(0, vy + i, W, vy + i, (int(10 + 26 * t), int(14 + 20 * t), int(28 + 40 * t)))
    # 远处山坡 + 太阳
    c.d.ellipse([(W * .70) * c.s, (vy + vh * .18) * c.s, (W * .86) * c.s, (vy + vh * .52) * c.s],
                fill=(240, 208, 160, 80))
    c.d.polygon([(0, (vy + vh * .78) * c.s), (W * .22 * c.s, (vy + vh * .56) * c.s),
                 (W * .46 * c.s, (vy + vh * .80) * c.s), (W * .62 * c.s, (vy + vh * .70) * c.s),
                 (W * c.s, (vy + vh * .86) * c.s), (W * c.s, (vy + vh) * c.s),
                 (0, (vy + vh) * c.s)], fill=(18, 26, 40))
    c.d.polygon([(0, (vy + vh) * c.s), (W * .38 * c.s, (vy + vh * .70) * c.s),
                 (W * .74 * c.s, (vy + vh) * c.s)], fill=(8, 10, 16, 235))

    for txt, fx, fy2, fs in [("这个 BGM 我听了十年", .05, .12, 13), ("考古成功 2006 留名", .55, .12, 12),
                             ("前方高能预警", .18, .34, 13), ("2333333", .62, .34, 12)]:
        x, y = W * fx, vy + vh * fy2
        for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            c.text(x + dx, y + dy, txt, fs * k, (0, 0, 0))
        c.text(x, y, txt, fs * k, (255, 255, 255))

    cy = H - sk
    c.rect(0, cy, W, sk, fill=FACE)
    c.line(0, cy, W, cy, HILIGHT)
    c.line(0, cy + 1, W, cy + 1, (200, 196, 182))
    c.line(0, cy + sk - 1, W, cy + sk - 1, SHADOW)

    tx0, tx1 = 8 * k, W - 124 * k
    ty2 = cy + 9 * k
    c.sunken(tx0, ty2, tx1 - tx0, 10 * k, (245, 244, 234))
    prog = tx0 + (tx1 - tx0) * .26
    c.rect(tx0 + 1, ty2 + 1, prog - tx0 - 1, 10 * k - 2, fill=(49, 106, 197))
    c.raised(prog - 4 * k, ty2 - 1, 8 * k, 10 * k + 1, FACE)
    c.text(W - 8 * k, cy + 10 * k, "00:03:12 / 00:12:34", 11 * k, TXT, anchor="rt")

    by, bw, bh = cy + 32 * k, 44 * k, 26 * k
    x = 8 * k
    for kind in ("prev", "play", "pause", "next"):
        c.raised(x, by, bw, bh)
        mx, my = x + bw / 2, by + bh / 2
        if kind == "play":
            c.d.polygon([((mx - 4 * k) * c.s, (my - 6 * k) * c.s), ((mx - 4 * k) * c.s, (my + 6 * k) * c.s),
                         ((mx + 6 * k) * c.s, my * c.s)], fill=(20, 20, 20))
        elif kind == "pause":
            c.rect(mx - 6 * k, my - 6 * k, 4 * k, 12 * k, fill=(20, 20, 20))
            c.rect(mx + 2 * k, my - 6 * k, 4 * k, 12 * k, fill=(20, 20, 20))
        elif kind == "prev":
            c.rect(mx - 8 * k, my - 6 * k, 2 * k, 12 * k, fill=(20, 20, 20))
            c.d.polygon([((mx + 5 * k) * c.s, (my - 6 * k) * c.s), ((mx + 5 * k) * c.s, (my + 6 * k) * c.s),
                         ((mx - 5 * k) * c.s, my * c.s)], fill=(20, 20, 20))
        else:
            c.rect(mx + 6 * k, my - 6 * k, 2 * k, 12 * k, fill=(20, 20, 20))
            c.d.polygon([((mx - 5 * k) * c.s, (my - 6 * k) * c.s), ((mx - 5 * k) * c.s, (my + 6 * k) * c.s),
                         ((mx + 5 * k) * c.s, my * c.s)], fill=(20, 20, 20))
        x += bw + 4 * k

    right = [("弹幕 开", 76), ("480P", 56), ("全屏", 56)]
    rx = W - 8 * k
    for name, ww in reversed(right):
        rx -= ww * k
        c.raised(rx, by, ww * k, bh)
        c.text(rx + ww * k / 2, by + bh / 2, name, 11 * k, TXT, anchor="cm")
        rx -= 4 * k
    c.save(out)


def main():
    os.makedirs(OUT, exist_ok=True)
    # 240x320 基准
    home(240, 320, 1, os.path.join(OUT, "01_home_240x320.png"))
    detail(240, 320, 1, os.path.join(OUT, "02_detail_240x320.png"))
    login(240, 320, 1, os.path.join(OUT, "03_login_240x320.png"))
    settings(240, 320, 1, os.path.join(OUT, "04_settings_240x320.png"))
    # 480x800（固定元素 2x，多出的高度给列表）
    home(480, 800, 2, os.path.join(OUT, "05_home_480x800.png"))
    detail(480, 800, 2, os.path.join(OUT, "06_detail_480x800.png"))
    # 横屏播放器 800x480（逻辑 400x240）
    player(800, 480, 2, os.path.join(OUT, "07_player_800x480.png"))


if __name__ == "__main__":
    main()
