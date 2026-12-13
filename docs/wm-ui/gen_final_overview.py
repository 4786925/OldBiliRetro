# -*- coding: utf-8 -*-
"""把 final/ 里的七张图拼成一张总览。"""
import os
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FINAL = os.path.join(HERE, "final")
FB = ImageFont.truetype(r"C:\Windows\Fonts\msyhbd.ttc", 20)
FS = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 15)

q = [("01_home_240x320.png", "首页 / 推荐"),
     ("02_detail_240x320.png", "视频详情"),
     ("03_login_240x320.png", "登录"),
     ("04_settings_240x320.png", "设置")]
big = [("05_home_480x800.png", "HD2 480×800（2×，8 行）", .5),
       ("07_player_800x480.png", "横屏播放器 800×480", .5)]

GAP, TOP = 16, 58
row1 = [Image.open(os.path.join(FINAL, f)).convert("RGB") for f, _ in q]
w1 = sum(im.width for im in row1) + GAP * (len(row1) + 1)
row2 = []
for f, _, sc in big:
    im = Image.open(os.path.join(FINAL, f)).convert("RGB")
    row2.append(im.resize((int(im.width * sc), int(im.height * sc)), Image.LANCZOS))
w2 = sum(im.width for im in row2) + GAP * (len(row2) + 1)
W = max(w1, w2)
H = TOP + row1[0].height + 26 + max(im.height for im in row2) + 44
canvas = Image.new("RGB", (W, H), (236, 233, 216))
d = ImageDraw.Draw(canvas)
d.text((GAP, 14), "OldBiliWM · Windows Mobile 5 风格 · 240×320 基准", font=FB, fill=(20, 20, 20))
d.text((GAP, 38), "固定元素 1:1，480×800 严格 2×；列表不放封面；全部 1px Win32 3D 斜面",
       font=FS, fill=(80, 80, 80))

x = GAP
for im, (_, label) in zip(row1, q):
    d.rectangle([x - 1, TOP - 1, x + im.width, TOP + im.height], outline=(128, 128, 128))
    canvas.paste(im, (x, TOP))
    d.text((x, TOP + im.height + 6), label, font=FS, fill=(70, 70, 70))
    x += im.width + GAP

y2 = TOP + row1[0].height + 26
x = GAP
for im, (_, label, _s) in zip(row2, big):
    d.rectangle([x - 1, y2 - 1, x + im.width, y2 + im.height], outline=(128, 128, 128))
    canvas.paste(im, (x, y2))
    d.text((x, y2 + im.height + 6), label, font=FS, fill=(70, 70, 70))
    x += im.width + GAP

out = os.path.join(HERE, "final", "00_all.png")
canvas.save(out)
print("saved", out, canvas.size)
