# -*- coding: utf-8 -*-
"""
OldBiliWM（OldBiliRetro 的 Windows Mobile 移植版）UI 效果图生成器。

设计基准：480x800 @192dpi（HTC HD2），同一套逻辑坐标缩放到 240x320 @96dpi。
所有尺寸都在 480 宽度下以 px 给出，QVGA 用 spec 里的另一组值。
运行： python gen_mockups.py
"""
import math
import os
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = HERE

# ---------------------------------------------------------------- 调色板
C = {
    "bg":      (14, 21, 32),
    "bg2":     (16, 26, 36),
    "surf":    (22, 32, 43),
    "surf2":   (30, 43, 58),
    "line":    (34, 48, 63),
    "txt":     (234, 240, 245),
    "txt2":    (150, 168, 184),
    "txt3":    (95, 114, 132),
    "acc":     (53, 168, 224),
    "acc_d":   (31, 127, 174),
    "pink":    (232, 99, 154),
    "ok":      (79, 191, 139),
    "warn":    (224, 162, 63),
    "black":   (0, 0, 0),
    "white":   (255, 255, 255),
}

FONT_R = r"C:\Windows\Fonts\msyh.ttc"
FONT_B = r"C:\Windows\Fonts\msyhbd.ttc"


# ---------------------------------------------------------------- 画布
class UI:
    def __init__(self, w, h, ss=2):
        self.w, self.h, self.s = w, h, ss
        self.img = Image.new("RGB", (w * ss, h * ss), C["bg"])
        self.d = ImageDraw.Draw(self.img, "RGBA")
        self._fc = {}

    def font(self, size, bold=False):
        key = (size, bold)
        if key not in self._fc:
            self._fc[key] = ImageFont.truetype(FONT_B if bold else FONT_R, int(size * self.s))
        return self._fc[key]

    def rect(self, x, y, w, h, fill=None, outline=None, width=1, r=0):
        x, y, w, h, s = x * self.s, y * self.s, w * self.s, h * self.s, self.s
        box = [x, y, x + w - 1, y + h - 1]
        if r:
            self.d.rounded_rectangle(box, radius=r * s, fill=fill,
                                     outline=outline, width=max(1, int(width * s)))
        else:
            self.d.rectangle(box, fill=fill, outline=outline, width=max(1, int(width * s)))

    def line(self, x1, y1, x2, y2, color, width=1):
        s = self.s
        self.d.line([x1 * s, y1 * s, x2 * s, y2 * s], fill=color, width=max(1, int(width * s)))

    def text(self, x, y, s_, size, color, bold=False, anchor="lt", maxw=None):
        f = self.font(size, bold)
        txt = s_
        if maxw is not None and self._len(txt, f) > maxw * self.s:
            while txt and self._len(txt + "…", f) > maxw * self.s:
                txt = txt[:-1]
            txt += "…"
        wpx = self._len(txt, f)
        S = self.s
        ax, ay = anchor[0], anchor[1]
        px = x * S - (wpx / 2 if ax == "c" else wpx if ax == "r" else 0)
        asc, desc = f.getmetrics()
        hpx = asc + desc
        py = y * S - (hpx / 2 if ay == "m" else hpx if ay == "b" else 0)
        self.d.text((px, py), txt, font=f, fill=color)
        return wpx / S

    def _len(self, t, f):
        return self.d.textlength(t, font=f)

    def tw(self, t, size, bold=False):
        return self._len(t, self.font(size, bold)) / self.s

    def wrap(self, s_, size, maxw, maxlines=2, bold=False):
        f = self.font(size, bold)
        lines, cur = [], ""
        for ch in s_:
            if self._len(cur + ch, f) <= maxw * self.s:
                cur += ch
            else:
                lines.append(cur)
                cur = ch
                if len(lines) == maxlines:
                    break
        if len(lines) < maxlines:
            lines.append(cur)
        else:
            while lines[-1] and self._len(lines[-1] + "…", f) > maxw * self.s:
                lines[-1] = lines[-1][:-1]
            lines[-1] += "…"
        return lines

    def done(self, path):
        self.img.resize((self.w, self.h), Image.LANCZOS).save(path)
        print("saved", path)


# ---------------------------------------------------------------- 图标
def i_play(u, cx, cy, sz, col):
    r = sz / 2
    u.d.polygon([((cx - r * .62) * u.s, (cy - r * .82) * u.s),
                 ((cx - r * .62) * u.s, (cy + r * .82) * u.s),
                 ((cx + r * .86) * u.s, cy * u.s)], fill=col)


def i_pause(u, cx, cy, sz, col):
    r = sz / 2
    u.rect(cx - r * .52, cy - r * .78, r * .42, r * 1.56, fill=col, r=1)
    u.rect(cx + r * .12, cy - r * .78, r * .42, r * 1.56, fill=col, r=1)


def i_back(u, cx, cy, sz, col):
    r = sz / 2
    w = max(1.6, sz * .11)
    u.line(cx + r * .3, cy - r * .55, cx - r * .42, cy, col, w)
    u.line(cx - r * .42, cy, cx + r * .3, cy + r * .55, col, w)


def i_chev(u, cx, cy, sz, col):
    r = sz / 2
    w = max(1.5, sz * .10)
    u.line(cx - r * .25, cy - r * .45, cx + r * .3, cy, col, w)
    u.line(cx + r * .3, cy, cx - r * .25, cy + r * .45, col, w)


def i_search(u, cx, cy, sz, col):
    r = sz / 2
    w = max(1.6, sz * .11)
    rr = r * .42
    u.d.ellipse([(cx - r * .62 - rr) * u.s, (cy - r * .62 - rr) * u.s,
                 (cx - r * .62 + rr) * u.s, (cy - r * .62 + rr) * u.s],
                outline=col, width=max(1, int(w * u.s)))
    u.line(cx - r * .28, cy - r * .28, cx + r * .55, cy + r * .55, col, w)


def i_home(u, cx, cy, sz, col):
    r = sz / 2
    u.d.polygon([(cx * u.s, (cy - r * .78) * u.s),
                 ((cx - r * .86) * u.s, (cy + r * .02) * u.s),
                 ((cx + r * .86) * u.s, (cy + r * .02) * u.s)], fill=col)
    u.rect(cx - r * .60, cy + r * .02, r * 1.2, r * .78, fill=col, r=r * .08)


def i_grid(u, cx, cy, sz, col):
    r = sz / 2
    q = r * .40
    g = r * .10
    for dx in (-1, 1):
        for dy in (-1, 1):
            u.rect(cx + dx * (q / 2 + g / 2) - q / 2, cy + dy * (q / 2 + g / 2) - q / 2,
                   q, q, fill=col, r=r * .14)


def i_msg(u, cx, cy, sz, col):
    r = sz / 2
    u.rect(cx - r * .86, cy - r * .72, r * 1.72, r * 1.24, fill=col, r=r * .22)
    u.d.polygon([((cx - r * .40) * u.s, (cy + r * .5) * u.s),
                 ((cx - r * .04) * u.s, (cy + r * .5) * u.s),
                 ((cx - r * .32) * u.s, (cy + r * .88) * u.s)], fill=col)


def i_user(u, cx, cy, sz, col):
    r = sz / 2
    u.d.ellipse([(cx - r * .34) * u.s, (cy - r * .80) * u.s,
                 (cx + r * .34) * u.s, (cy - r * .12) * u.s], fill=col)
    u.d.pieslice([(cx - r * .72) * u.s, (cy - r * .12) * u.s,
                  (cx + r * .72) * u.s, (cy + r * 1.18) * u.s], 180, 360, fill=col)


def i_star(u, cx, cy, sz, col):
    r = sz / 2
    pts = []
    for k in range(10):
        ang = -math.pi / 2 + k * math.pi / 5
        rad = r * (.92 if k % 2 == 0 else .38)
        pts.append(((cx + math.cos(ang) * rad) * u.s, (cy + math.sin(ang) * rad) * u.s))
    u.d.polygon(pts, fill=col)


def i_down(u, cx, cy, sz, col):
    r = sz / 2
    w = max(1.6, sz * .12)
    u.line(cx, cy - r * .78, cx, cy + r * .22, col, w)
    u.line(cx - r * .40, cy - r * .16, cx, cy + r * .26, col, w)
    u.line(cx + r * .40, cy - r * .16, cx, cy + r * .26, col, w)
    u.line(cx - r * .62, cy + r * .70, cx + r * .62, cy + r * .70, col, w)


def i_more(u, cx, cy, sz, col):
    r = sz / 2
    for dx in (-1, 0, 1):
        u.d.ellipse([(cx + dx * r * .62 - r * .11) * u.s, (cy - r * .11) * u.s,
                     (cx + dx * r * .62 + r * .11) * u.s, (cy + r * .11) * u.s], fill=col)


def i_expand(u, cx, cy, sz, col):
    r = sz / 2
    w = max(1.5, sz * .10)
    for sx in (-1, 1):
        for sy in (-1, 1):
            u.line(cx + sx * r * .62, cy + sy * r * .62, cx + sx * r * .18, cy + sy * r * .62, col, w)
            u.line(cx + sx * r * .62, cy + sy * r * .62, cx + sx * r * .62, cy + sy * r * .18, col, w)


def i_gear(u, cx, cy, sz, col):
    r = sz / 2
    w = max(1.4, sz * .11)
    u.d.ellipse([(cx - r * .44) * u.s, (cy - r * .44) * u.s,
                 (cx + r * .44) * u.s, (cy + r * .44) * u.s],
                outline=col, width=max(1, int(w * u.s)))
    for k in range(8):
        a = k * math.pi / 4
        u.line(cx + math.cos(a) * r * .56, cy + math.sin(a) * r * .56,
               cx + math.cos(a) * r * .80, cy + math.sin(a) * r * .80, col, w * 1.6)


# ---------------------------------------------------------------- 封面占位
def cover_art(u, x, y, w, h, seed):
    palettes = [
        ((12, 26, 44), (26, 92, 148), (255, 176, 92)),
        ((34, 14, 34), (132, 40, 96), (255, 150, 180)),
        ((10, 32, 30), (24, 110, 96), (196, 240, 150)),
        ((36, 26, 10), (146, 96, 22), (255, 214, 140)),
        ((14, 20, 46), (52, 74, 168), (150, 190, 255)),
    ]
    a, b, c = palettes[seed % len(palettes)]
    for i in range(int(h)):
        t = i / max(1, h - 1)
        col = tuple(int(a[k] + (b[k] - a[k]) * t) for k in range(3))
        u.d.line([x * u.s, (y + i) * u.s, (x + w) * u.s, (y + i) * u.s], fill=col)
    for k in range(3):
        off = ((seed * 7 + k * 23) % 100) / 100.0
        x0 = x - w * .1 + w * off
        u.d.polygon([(x0 * u.s, (y + h) * u.s),
                     ((x0 + w * .16) * u.s, (y + h) * u.s),
                     ((x0 + w * .42) * u.s, y * u.s),
                     ((x0 + w * .26) * u.s, y * u.s)], fill=(255, 255, 255, 15))
    r = h * (.34 + .07 * (seed % 3))
    cx, cy = x + w * (.70 + .07 * (seed % 2)), y + h * .26
    u.d.ellipse([(cx - r) * u.s, (cy - r) * u.s, (cx + r) * u.s, (cy + r) * u.s], fill=c + (44,))
    for i in range(int(h * .30)):
        t = i / max(1, h * .30)
        u.d.line([x * u.s, (y + h - h * .30 + i) * u.s, (x + w) * u.s,
                  (y + h - h * .30 + i) * u.s], fill=(0, 0, 0, int(105 * t * t)))


def chip(u, x, y, txt, size=20, fg=None, bg=None, padx=14, h=34, r=None, bold=False):
    fg = fg or C["txt"]
    bg = bg or (0, 0, 0, 150)
    w = u.tw(txt, size, bold) + padx * 2
    rr = h / 2 if r is None else r
    u.rect(x, y, w, h, fill=bg, r=rr)
    u.text(x + padx, y + h / 2, txt, size, fg, bold=bold, anchor="lm")
    return w


def toggle(u, x, y, w, h, on):
    u.rect(x, y, w, h, fill=C["acc"] if on else C["surf2"], r=h / 2)
    k = h - 6
    kx = x + w - k - 3 if on else x + 3
    u.rect(kx, y + 3, k, k, fill=C["white"], r=k / 2)


def scrollbar(u, x, y0, y1, thumb_h, pos=0.0):
    u.rect(x, y0, 4, y1 - y0, fill=(255, 255, 255, 18), r=2)
    ty = y0 + (y1 - y0 - thumb_h) * pos
    u.rect(x, ty, 4, thumb_h, fill=(255, 255, 255, 60), r=2)


# ---------------------------------------------------------------- 规格
VGA = dict(m=16, header=64, tab=104, row=112, thumb=(160, 90),
           f_title=30, f_row=25, f_meta=21, f_small=19, f_tab=21,
           icon=40, gap=12)

QVGA = dict(m=8, header=40, tab=58, row=72, thumb=(96, 54),
            f_title=18, f_row=16, f_meta=13, f_small=12, f_tab=13,
            icon=26, gap=6)


# ---------------------------------------------------------------- 首页
def screen_home(w=480, h=800, sp=VGA, qvga=False):
    u = UI(w, h)
    m, hh, tb = sp["m"], sp["header"], sp["tab"]
    u.rect(0, 0, w, h, fill=C["bg"])

    u.rect(0, 0, w, hh, fill=C["bg2"])
    u.line(0, hh - 1, w, hh - 1, C["line"], 1)
    bx, by = m + 4, hh / 2
    step = 5 if qvga else 8
    for k in (-1, 0, 1):
        u.line(bx, by + k * step, bx + (14 if qvga else 20), by + k * step, C["txt"],
               1.8 if qvga else 2.6)
    u.text(m + (30 if qvga else 44), hh / 2, "推荐", sp["f_title"], C["txt"],
           bold=True, anchor="lm")
    i_search(u, w - m - (8 if qvga else 14), hh / 2, sp["icon"] * .82, C["txt"])

    if not qvga:
        ty, th = hh, 54
        for i, (t, on) in enumerate([("推荐", True), ("排行", False), ("分区", False)]):
            cx = w / 3 * (i + .5)
            u.text(cx, ty + th / 2 - 2, t, 24, C["acc"] if on else C["txt2"], bold=on, anchor="cm")
            if on:
                u.rect(cx - 34, ty + th - 8, 68, 5, fill=C["acc"], r=2.5)
        u.line(0, ty + th - 1, w, ty + th - 1, C["line"], 1)
        top = ty + th
    else:
        top = hh

    rows = [
        ("【4K修复】孤独摇滚 第1话 那个乐队", "波奇酱Official", "128.4万", "12:34", 0, "新"),
        ("用 Windows Mobile 的触屏玩音游是什么体验", "复古数码研究所", "42.1万", "08:20", 1, None),
        ("2010年 B站 首页长什么样？考古录像", "考古学家阿伟", "9.8万", "15:02", 2, "热"),
        ("【MMD】把初音未来放进 WP7 待机画面", "MMD搬运工", "23.6万", "03:47", 3, None),
        ("《赛博朋克2077》在 1GHz 单核上跑起来了", "极客老王", "310.2万", "21:15", 4, "火"),
    ]
    y = top + 4
    tw_, th_ = sp["thumb"]
    i = 0
    while y + sp["row"] <= h - tb + 2:
        title, up, play, dur, seed, tag = rows[i % len(rows)]
        cover_art(u, m, y + (sp["row"] - th_) / 2, tw_, th_, seed)
        dw = u.tw(dur, sp["f_small"] - 2) + 10
        dy = y + (sp["row"] - th_) / 2 + th_ - sp["f_small"] - 3
        u.rect(m + tw_ - dw - 5, dy, dw, sp["f_small"] + 4, fill=(0, 0, 0, 170), r=3)
        u.text(m + tw_ - dw, dy + 2, dur, sp["f_small"] - 2, (255, 255, 255, 235))
        tx = m + tw_ + sp["gap"] + 2
        av = w - m - tx
        if not qvga:
            u.text(tx, y + 16, title, sp["f_row"], C["txt"], bold=True, maxw=av)
            u.text(tx, y + 48, up, sp["f_meta"], C["txt2"], maxw=av - (30 if tag else 0))
            if tag:
                chip(u, tx + min(u.tw(up, sp["f_meta"]), av - 34) + 8, y + 44, tag, 17,
                     fg=C["pink"], bg=(232, 99, 154, 38), padx=7, h=24)
            u.text(tx, y + 80, play + "播放 · 3天前", sp["f_small"], C["txt3"], maxw=av)
        else:
            u.text(tx, y + 8, title, sp["f_row"], C["txt"], bold=True, maxw=av)
            u.text(tx, y + 32, play + "播放", sp["f_meta"], C["txt2"], maxw=av)
            u.text(tx, y + 50, up, sp["f_meta"] - 1, C["txt3"], maxw=av)
        y += sp["row"]
        u.line(m, y, w, y, C["line"], 1)
        i += 1

    ty = h - tb
    u.rect(0, ty, w, tb, fill=C["bg2"])
    u.line(0, ty, w, ty, C["line"], 1)
    tabs = [("首页", i_home, True), ("分区", i_grid, False), ("消息", i_msg, False), ("我的", i_user, False)]
    seg = w / 4
    for k, (t, fn, on) in enumerate(tabs):
        cx = seg * (k + .5)
        col = C["acc"] if on else C["txt3"]
        fn(u, cx, ty + (sp["icon"] / 2 + 14 if not qvga else 18), sp["icon"], col)
        u.text(cx, ty + (sp["icon"] + 24 if not qvga else 34), t, sp["f_tab"],
               C["acc"] if on else C["txt2"], bold=on, anchor="mt")
        if on:
            u.rect(cx - 26, ty + 2, 52, 5, fill=C["acc"], r=2.5)
    return u


# ---------------------------------------------------------------- 详情
def screen_detail(w=480, h=800):
    u = UI(w, h)
    m, hh = 16, 64
    u.rect(0, 0, w, h, fill=C["bg"])
    u.rect(0, 0, w, hh, fill=C["bg2"])
    u.line(0, hh - 1, w, hh - 1, C["line"], 1)
    i_back(u, m + 14, hh / 2, 34, C["txt"])
    u.text(m + 40, hh / 2, "视频详情", 26, C["txt"], bold=True, anchor="lm")
    i_more(u, w - m - 16, hh / 2, 30, C["txt"])

    cw, ch = w, 270
    cover_art(u, 0, hh, cw, ch, 0)
    for i in range(90):
        a = int(170 * (i / 90) ** 1.5)
        u.d.line([0, (hh + ch - 90 + i) * u.s, cw * u.s, (hh + ch - 90 + i) * u.s], fill=(0, 0, 0, a))
    px, py, pr = w / 2, hh + ch / 2 - 6, 44
    u.d.ellipse([(px - pr) * u.s, (py - pr) * u.s, (px + pr) * u.s, (py + pr) * u.s],
                fill=(10, 14, 20, 175), outline=(255, 255, 255, 215), width=int(2 * u.s))
    i_play(u, px, py, 40, (255, 255, 255, 238))
    chip(u, m, hh + ch - 44, "4K 修复", 19, fg=C["txt"], bg=(0, 0, 0, 160), h=32)
    u.text(w - m, hh + ch - 28, "12:34", 21, (255, 255, 255, 235), anchor="rm")

    y = hh + ch + 12
    for ln in u.wrap("【4K修复】孤独摇滚 第1话 那个乐队！", 30, w - m * 2, 2, bold=True):
        u.text(m, y, ln, 30, C["txt"], bold=True)
        y += 40
    y += 2
    u.text(m, y, "波奇酱Official · 2024-05-12 · 128.4万播放", 21, C["txt2"], maxw=w - m * 2)
    y += 26
    u.text(m, y, "全 12P · 弹幕 1.2万 · 评论 3421", 20, C["txt3"], maxw=w - m * 2)

    y += 30
    bh = 88
    u.rect(m, y, 208, bh, fill=C["acc"], r=8)
    i_play(u, m + 38, y + bh / 2, 34, C["white"])
    u.text(m + 64, y + bh / 2, "立即播放", 26, C["white"], bold=True, anchor="lm")
    u.rect(m + 220, y, 108, bh, fill=C["surf2"], r=8)
    i_star(u, m + 246, y + bh / 2, 30, C["warn"])
    u.text(m + 268, y + bh / 2, "收藏", 23, C["txt"], anchor="lm")
    u.rect(m + 340, y, 108, bh, fill=C["surf2"], r=8)
    i_down(u, m + 366, y + bh / 2, 30, C["txt"])
    u.text(m + 388, y + bh / 2, "下载", 23, C["txt"], anchor="lm")
    y += bh + 16

    u.line(m, y, w - m, y, C["line"], 1)
    y += 12
    u.text(m, y, "分P", 24, C["txt"], bold=True)
    u.text(w - m - 22, y + 3, "全部 12P", 20, C["acc"], anchor="rt")
    i_chev(u, w - m - 14, y + 12, 18, C["acc"])
    y += 36

    for name, dur, cur in [("P1  那个乐队", "12:34", True), ("P2  明天也要打工", "12:31", False)]:
        u.rect(m, y, w - m * 2 - 8, 78, fill=(30, 60, 82) if cur else C["surf"], r=6)
        if cur:
            u.rect(m, y, 6, 78, fill=C["acc"], r=3)
        u.text(m + 22, y + 39, name, 24, C["txt"] if cur else C["txt2"], bold=cur, anchor="lm")
        u.text(w - m - 26, y + 39, dur, 20, C["txt3"], anchor="rm")
        y += 86

    scrollbar(u, w - 6, hh + 4, h - 8, 260, 0.06)
    for i in range(40):
        a = int(120 * (i / 40))
        u.d.line([m * u.s, (h - 40 + i) * u.s, (w - m) * u.s, (h - 40 + i) * u.s],
                 fill=(14, 21, 32, a))
    return u


# ---------------------------------------------------------------- 播放器（横屏）
def screen_player(w=800, h=480):
    u = UI(w, h)
    for i in range(h):
        t = i / h
        u.d.line([0, i * u.s, w * u.s, i * u.s],
                 fill=(int(16 + 36 * t), int(24 + 26 * t), int(44 + 52 * t)))
    u.d.ellipse([(w * .58) * u.s, (h * .16) * u.s, (w * 1.0) * u.s, (h * .80) * u.s],
                fill=(246, 206, 150, 38))
    u.d.polygon([(0, h * u.s), (w * .28 * u.s, h * .62 * u.s), (w * .56 * u.s, h * u.s)],
                fill=(11, 16, 27, 205))
    u.d.polygon([(w * .44 * u.s, h * u.s), (w * .74 * u.s, h * .56 * u.s), (w * u.s, h * u.s)],
                fill=(8, 12, 22, 220))

    for txt, x, y, fs in [("这个BGM我听了十年", 40, 96, 26),
                          ("考古成功 2026 留名", 420, 96, 24),
                          ("前方高能预警", 150, 166, 26),
                          ("2333333333", 500, 166, 24),
                          ("这画质放在 2010 年是神", 60, 236, 25)]:
        for dx, dy in ((-1.3, 0), (1.3, 0), (0, -1.3), (0, 1.3), (1, 1), (-1, 1), (1, -1), (-1, -1)):
            u.text(x + dx, y + dy, txt, fs, (0, 0, 0, 210))
        u.text(x, y, txt, fs, (255, 255, 255, 246))

    u.rect(0, 0, w, 68, fill=(8, 12, 20, 180))
    i_back(u, 34, 34, 34, C["white"])
    u.text(66, 34, "P1 那个乐队 · 480P · 硬解", 23, (255, 255, 255, 232), anchor="lm")
    i_more(u, w - 34, 34, 30, (255, 255, 255, 220))

    y0 = h - 168
    u.rect(0, y0, w, 168, fill=(8, 12, 20, 196))
    u.text(24, y0 + 26, "03:12", 22, (255, 255, 255, 225), anchor="lm")
    u.text(w - 24, y0 + 26, "-09:22", 22, (255, 255, 255, 160), anchor="rm")
    u.text(w - 130, y0 + 26, "弹幕 1.2万", 20, (255, 255, 255, 120), anchor="rm")

    bx0, bx1, by = 24, w - 24, y0 + 58
    u.rect(bx0, by - 4, bx1 - bx0, 8, fill=(255, 255, 255, 55), r=4)
    prog = .26
    u.rect(bx0, by - 4, (bx1 - bx0) * prog, 8, fill=C["acc"], r=4)
    kx = bx0 + (bx1 - bx0) * prog
    u.d.ellipse([(kx - 13) * u.s, (by - 13) * u.s, (kx + 13) * u.s, (by + 13) * u.s],
                fill=C["white"], outline=C["acc"], width=int(2 * u.s))

    cy = y0 + 120
    u.rect(38, cy - 13, 4, 26, fill=(255, 255, 255, 175))
    u.d.polygon([(62 * u.s, (cy - 14) * u.s), (62 * u.s, (cy + 14) * u.s), (40 * u.s, cy * u.s)],
                fill=(255, 255, 255, 175))
    u.d.ellipse([(112 - 34) * u.s, (cy - 34) * u.s, (112 + 34) * u.s, (cy + 34) * u.s], fill=C["acc"])
    i_pause(u, 112, cy, 32, C["white"])
    u.rect(180, cy - 13, 4, 26, fill=(255, 255, 255, 175))
    u.d.polygon([(160 * u.s, (cy - 14) * u.s), (160 * u.s, (cy + 14) * u.s), (182 * u.s, cy * u.s)],
                fill=(255, 255, 255, 175))
    u.rect(226, cy - 28, 140, 56, fill=(255, 255, 255, 26), r=8)
    u.text(242, cy, "选集 P1/12", 21, (255, 255, 255, 235), anchor="lm")
    i_chev(u, 354, cy, 16, (255, 255, 255, 190))

    u.rect(486, cy - 28, 126, 56, fill=(53, 168, 224, 58), r=8)
    u.text(500, cy, "弹幕 开", 21, (255, 255, 255, 240), anchor="lm")
    u.rect(624, cy - 28, 96, 56, fill=(255, 255, 255, 26), r=8)
    u.text(636, cy, "480P", 21, (255, 255, 255, 232), anchor="lm")
    i_expand(u, 758, cy, 40, (255, 255, 255, 218))
    return u


# ---------------------------------------------------------------- 登录
def screen_login(w=480, h=800):
    u = UI(w, h)
    m, hh = 16, 64
    u.rect(0, 0, w, h, fill=C["bg"])
    u.rect(0, 0, w, hh, fill=C["bg2"])
    u.line(0, hh - 1, w, hh - 1, C["line"], 1)
    i_back(u, m + 14, hh / 2, 34, C["txt"])
    u.text(m + 40, hh / 2, "登录", 26, C["txt"], bold=True, anchor="lm")

    y = hh + 24
    u.rect(m, y, w - m * 2, 104, fill=(53, 168, 224, 26), r=8)
    u.rect(m, y, 5, 104, fill=C["acc"], r=2.5)
    u.text(m + 22, y + 18, "登录信息只存在数据目录里", 22, C["txt"], bold=True)
    u.text(m + 22, y + 50, "换卡、换机器都不会掉登录", 21, C["txt2"])
    u.text(m + 22, y + 78, r"\Storage Card\OldBiliWM\data", 18, C["acc"])

    y += 128
    for title, desc, kind in [("扫码登录", "用手机对着二维码扫一下，最省事", "qr"),
                              ("账号密码登录", "支持短信验证码", "pwd"),
                              ("导入旧登录状态", "从 Android 版复制 SESSDATA", "cookie")]:
        u.rect(m, y, w - m * 2, 104, fill=C["surf"], r=8)
        u.rect(m + 14, y + 22, 60, 60, fill=C["surf2"], r=10)
        cx, cy = m + 44, y + 52
        if kind == "qr":
            for ox, oy in ((-13, -13), (7, -13), (-13, 7)):
                u.rect(cx + ox, cy + oy, 9, 9, fill=None, outline=C["acc"], width=2, r=1)
                u.rect(cx + ox + 3, cy + oy + 3, 3, 3, fill=C["acc"])
            for ox, oy in ((7, 5), (-2, 1), (3, 8), (-6, -3)):
                u.rect(cx + ox, cy + oy, 3, 3, fill=C["acc"])
        elif kind == "pwd":
            u.rect(cx - 14, cy - 4, 28, 21, fill=C["acc"], r=3)
            u.d.arc([(cx - 9) * u.s, (cy - 17) * u.s, (cx + 9) * u.s, (cy + 5) * u.s],
                    180, 360, fill=C["acc"], width=int(3 * u.s))
            u.rect(cx - 2, cy + 4, 4, 7, fill=C["bg"], r=1)
        else:
            u.rect(cx - 14, cy - 12, 28, 24, fill=None, outline=C["acc"], width=3, r=4)
            u.line(cx - 4, cy, cx + 7, cy, C["acc"], 3)
        u.text(m + 90, y + 34, title, 25, C["txt"], bold=True, anchor="lm")
        u.text(m + 90, y + 68, desc, 19, C["txt3"], anchor="lm", maxw=w - m * 2 - 110)
        i_chev(u, w - m - 22, y + 52, 22, C["txt3"])
        y += 116

    u.text(w / 2, h - 72, "登录代表同意 用户协议 与 隐私政策", 19, C["txt3"], anchor="cm")
    u.rect(w / 2 - 34, h - 48, 68, 4, fill=C["line"], r=2)
    return u


# ---------------------------------------------------------------- 我的 / 设置
def screen_mine(w=480, h=800):
    u = UI(w, h)
    m, hh = 16, 64
    u.rect(0, 0, w, h, fill=C["bg"])
    u.rect(0, 0, w, hh, fill=C["bg2"])
    u.line(0, hh - 1, w, hh - 1, C["line"], 1)
    u.text(m, hh / 2, "我的", 30, C["txt"], bold=True, anchor="lm")
    i_gear(u, w - m - 14, hh / 2, 34, C["txt"])

    y = hh + 12
    u.rect(m, y, w - m * 2, 100, fill=C["surf"], r=10)
    u.d.ellipse([(m + 14) * u.s, (y + 14) * u.s, (m + 86) * u.s, (y + 86) * u.s],
                fill=(53, 168, 224, 46), outline=C["acc"], width=int(2 * u.s))
    u.text(m + 50, y + 50, "波", 32, C["acc"], bold=True, anchor="cm")
    u.text(m + 102, y + 36, "波奇酱Official", 26, C["txt"], bold=True, anchor="lm")
    u.text(m + 102, y + 70, "Lv6 · 1.2万粉丝 · 已登录", 19, C["txt2"], anchor="lm")
    u.rect(w - m - 14 - 74, y + 30, 74, 40, fill=None, outline=C["line"], width=2, r=6)
    u.text(w - m - 14 - 37, y + 50, "退出", 19, C["txt2"], anchor="cm")

    def label(yy, t):
        u.text(m + 2, yy, t, 20, C["txt3"])
        return yy + 26

    def row(yy, title, value=None, kind="chev", sub=None, hrow=78):
        u.rect(m, yy, w - m * 2, hrow, fill=C["surf"], r=8)
        u.text(m + 18, yy + (hrow / 2 if not sub else 30), title, 23, C["txt"], anchor="lm")
        if sub:
            u.text(m + 18, yy + 58, sub, 18, C["txt3"], anchor="lm", maxw=w - 2 * m - 120)
        if kind == "chev":
            u.text(w - m - 42, yy + hrow / 2, value or "", 20, C["txt2"], anchor="rm")
            i_chev(u, w - m - 22, yy + hrow / 2, 20, C["txt3"])
        elif kind == "toggle":
            toggle(u, w - m - 18 - 72, yy + hrow / 2 - 23, 72, 46, value == "开")
        return yy + hrow + 8

    y = label(y + 118, "播放")
    y = row(y, "默认清晰度", "480P")
    y = row(y, "硬解优先", "开", kind="toggle")
    y = row(y, "自动续播上次进度", "开", kind="toggle")
    y = label(y + 10, "数据（便携）")
    y = row(y, "数据目录", None, "chev", sub=r"\Storage Card\OldBiliWM\data", hrow=88)
    y = row(y, "缓存占用", "128 MB")
    y = label(y + 10, "关于")
    y = row(y, "版本", "0.1.0 (CE)")
    return u


# ---------------------------------------------------------------- 组件规范
def screen_kit(w=480, h=980):
    u = UI(w, h)
    u.rect(0, 0, w, h, fill=C["bg"])
    m = 20
    u.text(m, 20, "OldBiliWM 组件与栅格", 28, C["txt"], bold=True)
    u.text(m, 58, "480×800 @192dpi · 16bpp · 无动画", 20, C["txt3"])

    y = 96
    u.rect(m, y, w - 2 * m, 120, fill=C["surf"], r=6)
    for x in range(m, w - m + 1, 16):
        u.line(x, y, x, y + 120, (53, 168, 224, 40), 1)
    u.text(m + 8, y + 8, "16px 栅格 / 页边距 16", 18, C["acc"])
    u.rect(m + 16, y + 40, w - 2 * (m + 16), 56, fill=None, outline=C["acc"], width=2, r=4)
    u.text(m + 24, y + 68, "内容区 448px 宽", 20, C["txt"], anchor="lm")

    y += 140
    u.text(m, y, "1. 列表行 112px（电阻屏友好：整行可点）", 21, C["txt"], bold=True)
    y += 34
    u.rect(m, y, w - 2 * m, 120, fill=C["surf"], r=6)
    cover_art(u, m + 12, y + 15, 160, 90, 1)
    u.text(m + 188, y + 24, "标题 25px 单行省略", 24, C["txt"])
    u.text(m + 188, y + 58, "UP · 播放量 21px", 20, C["txt2"])
    u.text(m + 188, y + 86, "时间 · 弹幕数 19px", 18, C["txt3"])
    y += 136
    u.text(m, y, "行高 112（缩略图 160×90）；最小可点 88×88", 18, C["txt3"])

    y += 36
    u.text(m, y, "2. 按钮 / 开关", 21, C["txt"], bold=True)
    y += 32
    u.rect(m, y, 200, 88, fill=C["acc"], r=8)
    u.text(m + 100, y + 44, "主按钮", 26, C["white"], bold=True, anchor="cm")
    u.rect(m + 212, y, 108, 88, fill=C["surf2"], r=8)
    u.text(m + 212 + 54, y + 44, "次按钮", 22, C["txt"], anchor="cm")
    toggle(u, w - m - 88, y + 22, 88, 46, True)
    y += 104
    u.rect(m, y, w - 2 * m, 76, fill=(53, 168, 224, 30), r=8)
    u.text(m + 16, y + 38, "选中项：底色 8% 蓝 + 左侧 6px 蓝条", 20, C["acc"], anchor="lm")

    y += 96
    u.text(m, y, "3. 底栏 104px / 4 等分 / 图标 40 + 文字 21", 21, C["txt"], bold=True)
    y += 32
    u.rect(m, y, w - 2 * m, 104, fill=C["bg2"], r=6)
    u.line(m, y, w - m, y, C["line"], 1)
    seg = (w - 2 * m) / 4
    for k, (t, fn, on) in enumerate([("首页", i_home, True), ("分区", i_grid, False),
                                     ("消息", i_msg, False), ("我的", i_user, False)]):
        cx = m + seg * (k + .5)
        fn(u, cx, y + 34, 40, C["acc"] if on else C["txt3"])
        u.text(cx, y + 72, t, 21, C["acc"] if on else C["txt2"], bold=on, anchor="cm")
        if on:
            u.rect(cx - 26, y + 3, 52, 5, fill=C["acc"], r=2.5)

    y += 124
    u.text(m, y, "4. 配色（16bpp 安全：纯色块，不用渐变）", 21, C["txt"], bold=True)
    y += 32
    cols = [("底 bg", C["bg"]), ("面板", C["surf"]), ("描边", C["line"]), ("主色", C["acc"]),
            ("强调", C["pink"]), ("正文", C["txt"]), ("次要", C["txt2"])]
    bw = (w - 2 * m - 6 * 6) / 7
    for k, (n, c) in enumerate(cols):
        x = m + k * (bw + 6)
        u.rect(x, y, bw, 56, fill=c, r=4, outline=C["line"])
        u.text(x + bw / 2, y + 66, n, 15, C["txt3"], anchor="cm")
    return u


# ---------------------------------------------------------------- 主流程
def main():
    os.makedirs(OUT, exist_ok=True)
    screen_home(480, 800, VGA).done(os.path.join(OUT, "01_home_480x800.png"))
    screen_detail().done(os.path.join(OUT, "02_detail_480x800.png"))
    screen_player().done(os.path.join(OUT, "03_player_800x480.png"))
    screen_login().done(os.path.join(OUT, "04_login_480x800.png"))
    screen_mine().done(os.path.join(OUT, "05_mine_480x800.png"))
    screen_home(240, 320, QVGA, qvga=True).done(os.path.join(OUT, "06_home_240x320.png"))
    screen_kit().done(os.path.join(OUT, "07_kit_480x980.png"))


if __name__ == "__main__":
    main()
