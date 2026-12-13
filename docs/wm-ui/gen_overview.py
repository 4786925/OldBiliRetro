# -*- coding: utf-8 -*-
"""把几张效果图拼成一张总览图，方便一眼看完。"""
import os
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
F = ImageFont.truetype(r"C:\Windows\Fonts\msyhbd.ttc", 22)
FS = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 18)

items = [
    ("01_home_480x800.png", "首页 / 推荐", 480, 800),
    ("02_detail_480x800.png", "视频详情", 480, 800),
    ("04_login_480x800.png", "登录", 480, 800),
    ("05_mine_480x800.png", "我的 / 设置", 480, 800),
]
SCALE = 0.72
GAP = 24
TOP = 64

thumbs = []
for fn, title, w, h in items:
    im = Image.open(os.path.join(HERE, fn)).convert("RGB")
    im = im.resize((int(w * SCALE), int(h * SCALE)), Image.LANCZOS)
    thumbs.append((im, title))

pw = thumbs[0][0].width
ph = thumbs[0][0].height
W = GAP + len(thumbs) * (pw + GAP)
H = TOP + ph + 56
canvas = Image.new("RGB", (W, H), (8, 12, 18))
d = ImageDraw.Draw(canvas)

d.text((GAP, 18), "OldBiliWM  ·  Windows Mobile 480×800  ·  无动画 / 大行高 / 电阻屏友好", font=F, fill=(234, 240, 245))

for i, (im, title) in enumerate(thumbs):
    x = GAP + i * (pw + GAP)
    y = TOP
    # 细边
    d.rectangle([x - 1, y - 1, x + pw, y + ph], outline=(34, 48, 63))
    canvas.paste(im, (x, y))
    d.text((x, y + ph + 12), title, font=FS, fill=(150, 168, 184))

out = os.path.join(HERE, "00_overview.png")
canvas.save(out)
print("saved", out, canvas.size)
