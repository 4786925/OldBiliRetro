# -*- coding: utf-8 -*-
"""
生成 OldBiliWM 的占位图标（.ico，内含 16/32/48 三个尺寸）。

风格对齐 UI：16×16 像素画、1px 黑描边、顶部一行高光、白色播放三角。
不是矢量缩放，是按 16×16 网格逐块填充，所以每个尺寸都是脆的。

运行： python make_icon.py
"""
import os
import struct

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "assets", "app.ico")

K = (0, 0, 0, 255)            # 描边
BLUE = (0, 96, 190, 255)      # 主色
LBLUE = (70, 150, 235, 255)   # 顶部高光
WHT = (255, 255, 255, 255)    # 播放三角
NONE = (0, 0, 0, 0)

# 16×16 网格：先用字符画出来，再按尺寸铺块
def build_grid():
    """16x16 网格：黑框 + 蓝底 + 顶部一行高光 + 右向白三角。"""
    g = [[NONE] * 16 for _ in range(16)]
    for y in range(1, 15):
        for x in range(1, 15):
            g[y][x] = BLUE
    for x in range(1, 15):          # 顶部高光
        g[2][x] = LBLUE
    for y in range(1, 15):          # 1px 黑框
        g[y][1] = K
        g[y][14] = K
    for x in range(1, 15):
        g[1][x] = K
        g[14][x] = K
    # 播放三角：左边垂直，向右侧收成尖，y=4..11
    for i, w in enumerate([1, 2, 3, 4, 4, 3, 2, 1]):
        y = 4 + i
        for k in range(w):
            g[y][5 + k] = WHT
    return g


GRID = build_grid()




def render(size):
    img = Image.new("RGBA", (16, 16), NONE)
    px = img.load()
    for y in range(16):
        for x in range(16):
            px[x, y] = GRID[y][x]
    if size == 16:
        return img
    return img.resize((size, size), Image.NEAREST)


def ico_bytes(images):
    """手写 ICO：32bpp BMP 条目（老 WM 的 shell 不认 PNG 图标）。"""
    header = struct.pack("<HHH", 0, 1, len(images))
    entries = b""
    data = b""
    offset = 6 + 16 * len(images)
    for size, im in images:
        rgba = im.tobytes("raw", "BGRA")
        rows = [rgba[y * size * 4:(y + 1) * size * 4] for y in range(size)]
        rows.reverse()
        xor = b"".join(rows)
        mask_row = ((size + 31) // 32) * 4
        and_mask = b"\x00" * (mask_row * size)
        dib = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0,
                          len(xor) + len(and_mask), 0, 0, 0, 0)
        payload = dib + xor + and_mask
        entries += struct.pack("<BBBBHHII", size, size, 0, 0, 1, 32, len(payload), offset)
        offset += len(payload)
        data += payload
    return header + entries + data


def main():
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    imgs = [(s, render(s)) for s in (16, 32, 48)]
    blob = ico_bytes(imgs)
    with open(OUT, "wb") as f:
        f.write(blob)
    print("saved", OUT, len(blob), "bytes")
    render(16).resize((128, 128), Image.NEAREST).save(os.path.join(HERE, "..", "assets", "app_preview.png"))


if __name__ == "__main__":
    main()
