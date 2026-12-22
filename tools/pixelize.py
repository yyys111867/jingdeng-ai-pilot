#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""pixelize.py —— 把生成出来的像素风图量化成游戏用的 16px 精灵（纯标准库，无第三方依赖）。

用法： python tools/pixelize.py <spec.json>

spec.json:
  {
    "source": "art-src/tiles.png",
    "grid": {"cols": 2, "rows": 2},
    "outDir": "JingDeng/Assets/Resources/Art",
    "sheet": "tools/art-preview/tiles.png",
    "cells": [
      {"id": "tile_wall", "mode": "opaque_fill", "w": 16, "h": 16},
      {"id": "tile_ladder", "mode": "key_fill", "w": 16, "h": 16}
    ]
  }

模式：
  opaque_fill  不抠背景，整格拉伸到目标尺寸（无缝贴图用）
  key_fill     抠掉背景色后整格拉伸到目标尺寸（要求主体在格内大小位置一致）
  key_fit      抠掉背景后裁到主体外接框，等比缩放放进目标尺寸并居中（物品用）
  同一 group 的格子先求并集外接框再裁剪（角色动画帧用，保证各帧相对位置一致）

可选参数：
  "resample": "dominant"             key_fill 改用块内主色降采样（保住平涂色相，适合角色帧）
  "extraPalette": ["7078F0", ...]    本 spec 专用追加色（只影响这份配置，不改全局 44 色）
"""

import json
import os
import struct
import sys
import zlib

# —— 《井灯》统一调色板：井壁冷灰蓝 + 灯暖金 + 水青 + 少量红/紫/苔绿 ——
PALETTE_HEX = [
    "0E1116", "1A212B", "252F3E", "2C3645", "3A4558", "4B5870",   # 暗部与石壁暗调
    "5A5F6E", "7A7F8E", "9A9FAB", "C4C7CF",                        # 石壁
    "3B2416", "5B3A22", "7C4F2B", "A8703C", "C89B6A", "E2C08D",   # 木头
    "6B4410", "8A5A14", "C88A1E", "F2B84B", "F2C14E", "FFE08A", "FFF6CF",  # 灯油与暖光
    "143A44", "1F4E5A", "2F7F86", "59C3B4", "9FE3D6",              # 水与青
    "5E1F1A", "7A2A22", "B8452F", "E05A4A", "F29A8A",              # 红
    "33264A", "4A3560", "7B5EA7", "B79AD6",                        # 紫
    "223524", "2F4A32", "4E7A45", "8DB36A",                        # 苔绿
    "8A93A3", "B8B4A8", "E8E2D0", "FFFFFF",                        # 中性灰白
    "F2E9D0", "D9C9A3", "B9A27A",                                  # 陶瓷与旧布
]


def hex_rgb(h):
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


PALETTE = [hex_rgb(h) for h in PALETTE_HEX]


# —— PNG 读 ——

def read_png(path):
    with open(path, "rb") as f:
        data = f.read()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("不是 PNG：" + path)
    pos = 8
    w = h = depth = ctype = interlace = 0
    plte = None
    trns = None
    idat = bytearray()
    while pos < len(data):
        ln = struct.unpack(">I", data[pos:pos + 4])[0]
        typ = data[pos + 4:pos + 8]
        body = data[pos + 8:pos + 8 + ln]
        pos += 12 + ln
        if typ == b"IHDR":
            w, h, depth, ctype, _comp, _filt, interlace = struct.unpack(">IIBBBBB", body)
        elif typ == b"PLTE":
            plte = body
        elif typ == b"tRNS":
            trns = body
        elif typ == b"IDAT":
            idat += body
        elif typ == b"IEND":
            break
    if depth != 8:
        raise ValueError("只支持 8 位深度，实际 %d" % depth)
    if interlace != 0:
        raise ValueError("不支持隔行扫描")
    channels = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}.get(ctype)
    if channels is None:
        raise ValueError("不支持的颜色类型 %d" % ctype)
    raw = zlib.decompress(bytes(idat))
    stride = w * channels
    out = bytearray(h * stride)
    prev = bytearray(stride)
    p = 0
    for y in range(h):
        ftype = raw[p]
        p += 1
        line = bytearray(raw[p:p + stride])
        p += stride
        if ftype == 1:
            for i in range(channels, stride):
                line[i] = (line[i] + line[i - channels]) & 255
        elif ftype == 2:
            for i in range(stride):
                line[i] = (line[i] + prev[i]) & 255
        elif ftype == 3:
            for i in range(stride):
                a = line[i - channels] if i >= channels else 0
                line[i] = (line[i] + ((a + prev[i]) >> 1)) & 255
        elif ftype == 4:
            for i in range(stride):
                a = line[i - channels] if i >= channels else 0
                b = prev[i]
                c = prev[i - channels] if i >= channels else 0
                pp = a + b - c
                pa = pp - a if pp >= a else a - pp
                pb = pp - b if pp >= b else b - pp
                pc = pp - c if pp >= c else c - pp
                pr = a if (pa <= pb and pa <= pc) else (b if pb <= pc else c)
                line[i] = (line[i] + pr) & 255
        out[y * stride:(y + 1) * stride] = line
        prev = line
    # 统一成 RGBA
    rgba = bytearray(w * h * 4)
    if ctype == 6:
        rgba[:] = out
    elif ctype == 2:
        for i in range(w * h):
            rgba[i * 4] = out[i * 3]
            rgba[i * 4 + 1] = out[i * 3 + 1]
            rgba[i * 4 + 2] = out[i * 3 + 2]
            rgba[i * 4 + 3] = 255
    elif ctype == 0:
        for i in range(w * h):
            v = out[i]
            rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = v
            rgba[i * 4 + 3] = 255
    elif ctype == 4:
        for i in range(w * h):
            v = out[i * 2]
            rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = v
            rgba[i * 4 + 3] = out[i * 2 + 1]
    else:  # 调色板
        for i in range(w * h):
            idx = out[i]
            rgba[i * 4] = plte[idx * 3]
            rgba[i * 4 + 1] = plte[idx * 3 + 1]
            rgba[i * 4 + 2] = plte[idx * 3 + 2]
            rgba[i * 4 + 3] = trns[idx] if (trns is not None and idx < len(trns)) else 255
    return w, h, rgba


# —— PNG 写 ——

def write_png(path, w, h, rgba):
    raw = bytearray()
    for y in range(h):
        raw.append(0)
        raw += rgba[y * w * 4:(y + 1) * w * 4]
    comp = zlib.compress(bytes(raw), 9)

    def chunk(tag, body):
        return struct.pack(">I", len(body)) + tag + body + struct.pack(">I", zlib.crc32(tag + body) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n"
    png += chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", comp)
    png += chunk(b"IEND", b"")
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "wb") as f:
        f.write(png)


# —— 抠背景 ——

def detect_bg(cell, w, h):
    """取格子边框上最常见的颜色（按 16 级分桶）作为背景色。"""
    counts = {}
    for x in range(w):
        for y in (0, h - 1):
            i = (y * w + x) * 4
            key = (cell[i] >> 4, cell[i + 1] >> 4, cell[i + 2] >> 4)
            counts[key] = counts.get(key, 0) + 1
    for y in range(h):
        for x in (0, w - 1):
            i = (y * w + x) * 4
            key = (cell[i] >> 4, cell[i + 1] >> 4, cell[i + 2] >> 4)
            counts[key] = counts.get(key, 0) + 1
    best = max(counts.items(), key=lambda kv: kv[1])[0]
    r = g = b = n = 0
    for x in range(w):
        for y in (0, h - 1):
            i = (y * w + x) * 4
            if (cell[i] >> 4, cell[i + 1] >> 4, cell[i + 2] >> 4) == best:
                r += cell[i]; g += cell[i + 1]; b += cell[i + 2]; n += 1
    for y in range(h):
        for x in (0, w - 1):
            i = (y * w + x) * 4
            if (cell[i] >> 4, cell[i + 1] >> 4, cell[i + 2] >> 4) == best:
                r += cell[i]; g += cell[i + 1]; b += cell[i + 2]; n += 1
    n = max(1, n)
    return (r // n, g // n, b // n)


def key_bg(cell, w, h, tol):
    """与背景色距离 <= tol 的像素全部透明。返回新的 RGBA。"""
    br, bg, bb = detect_bg(cell, w, h)
    out = bytearray(cell)
    tol2 = tol * tol * 3
    for i in range(0, w * h * 4, 4):
        dr = out[i] - br
        dg = out[i + 1] - bg
        db = out[i + 2] - bb
        if dr * dr + dg * dg + db * db <= tol2:
            out[i + 3] = 0
    return out, (br, bg, bb)


def bbox(cell, w, h):
    x0, y0, x1, y1 = w, h, -1, -1
    for y in range(h):
        row = y * w * 4
        for x in range(w):
            if cell[row + x * 4 + 3] > 0:
                if x < x0: x0 = x
                if x > x1: x1 = x
                if y < y0: y0 = y
                if y > y1: y1 = y
    if x1 < 0:
        return None
    return (x0, y0, x1 + 1, y1 + 1)


def crop(cell, w, h, box):
    x0, y0, x1, y1 = box
    cw, chh = x1 - x0, y1 - y0
    out = bytearray(cw * chh * 4)
    for y in range(chh):
        src = ((y0 + y) * w + x0) * 4
        out[y * cw * 4:(y + 1) * cw * 4] = cell[src:src + cw * 4]
    return out, cw, chh


def box_resize(cell, w, h, tw, th):
    """面积平均降采样；颜色按 alpha 加权，alpha 取覆盖率。"""
    out = bytearray(tw * th * 4)
    for oy in range(th):
        sy0 = oy * h // th
        sy1 = max(sy0 + 1, (oy + 1) * h // th)
        for ox in range(tw):
            sx0 = ox * w // tw
            sx1 = max(sx0 + 1, (ox + 1) * w // tw)
            r = g = b = a = n = 0
            for sy in range(sy0, sy1):
                base = sy * w * 4
                for sx in range(sx0, sx1):
                    i = base + sx * 4
                    al = cell[i + 3]
                    r += cell[i] * al
                    g += cell[i + 1] * al
                    b += cell[i + 2] * al
                    a += al
                    n += 1
            o = (oy * tw + ox) * 4
            if a > 0:
                out[o] = r // a
                out[o + 1] = g // a
                out[o + 2] = b // a
            out[o + 3] = a // n
    return out


def fit_into(cell, w, h, tw, th):
    """等比缩放后居中放进 tw×th（不拉伸）。"""
    scale = min(tw / float(w), th / float(h))
    sw = max(1, int(round(w * scale)))
    sh = max(1, int(round(h * scale)))
    small = box_resize(cell, w, h, sw, sh)
    out = bytearray(tw * th * 4)
    ox = (tw - sw) // 2
    oy = (th - sh) // 2
    for y in range(sh):
        src = y * sw * 4
        dst = ((oy + y) * tw + ox) * 4
        out[dst:dst + sw * 4] = small[src:src + sw * 4]
    return out


def dominant_resize(cell, w, h, tw, th, bin_shift=4):
    """块内主色降采样：每块取出现次数最多的颜色桶（桶内取均值），alpha 按不透明像素占比阈值二值化。
    适合平涂像素风原图：避免面积平均把细窄色块（围巾、眼睛）混成别的色相。"""
    out = bytearray(tw * th * 4)
    for oy in range(th):
        sy0 = oy * h // th
        sy1 = max(sy0 + 1, (oy + 1) * h // th)
        for ox in range(tw):
            sx0 = ox * w // tw
            sx1 = max(sx0 + 1, (ox + 1) * w // tw)
            buckets = {}
            total = 0
            opaque = 0
            for sy in range(sy0, sy1):
                row = sy * w * 4
                for sx in range(sx0, sx1):
                    total += 1
                    i = row + sx * 4
                    if cell[i + 3] == 0:
                        continue
                    opaque += 1
                    key = (cell[i] >> bin_shift, cell[i + 1] >> bin_shift, cell[i + 2] >> bin_shift)
                    b = buckets.get(key)
                    if b is None:
                        buckets[key] = [cell[i], cell[i + 1], cell[i + 2], 1]
                    else:
                        b[0] += cell[i]
                        b[1] += cell[i + 1]
                        b[2] += cell[i + 2]
                        b[3] += 1
            o = (oy * tw + ox) * 4
            if not buckets or opaque * 2 < total:
                continue
            best = max(buckets.values(), key=lambda v: v[3])
            out[o] = best[0] // best[3]
            out[o + 1] = best[1] // best[3]
            out[o + 2] = best[2] // best[3]
            out[o + 3] = 255
    return out


def nearest(r, g, b, palette=None):
    pal = palette or PALETTE
    best = pal[0]
    bd = 1 << 30
    for (pr, pg, pb) in pal:
        dr = r - pr
        dg = g - pg
        db = b - pb
        d = 2 * dr * dr + 4 * dg * dg + 3 * db * db
        if d < bd:
            bd = d
            best = (pr, pg, pb)
    return best


def quantize(cell, w, h, alpha_cut=110, palette=None):
    pal = palette or PALETTE
    out = bytearray(cell)
    for i in range(0, w * h * 4, 4):
        if out[i + 3] < alpha_cut:
            out[i + 3] = 0
            continue
        pr, pg, pb = nearest(out[i], out[i + 1], out[i + 2], pal)
        out[i] = pr
        out[i + 1] = pg
        out[i + 2] = pb
        out[i + 3] = 255
    return out


def shift_canvas(cell, w, h, dx, dy):
    """把整张精灵在 w×h 画布内平移 (dx, dy) 像素（负数向上/向左），移出画布的部分裁掉。"""
    out = bytearray(w * h * 4)
    for y in range(h):
        ny = y + dy
        if ny < 0 or ny >= h:
            continue
        for x in range(w):
            nx = x + dx
            if nx < 0 or nx >= w:
                continue
            s = (y * w + x) * 4
            d = (ny * w + nx) * 4
            out[d:d + 4] = cell[s:s + 4]
    return out


def upscale(cell, w, h, k):
    out = bytearray(w * k * h * k * 4)
    for y in range(h * k):
        sy = y // k
        for x in range(w * k):
            sx = x // k
            s = (sy * w + sx) * 4
            d = (y * w * k + x) * 4
            out[d:d + 4] = cell[s:s + 4]
    return out


def make_sheet(sprites, path, scale=8, gap=3, bg=(14, 17, 22)):
    """把所有精灵按顺序排成一行（每行最多 10 个），放大 scale 倍，写成预览图。"""
    per_row = 10
    cw = max(s[1] for s in sprites) * scale + gap
    chh = max(s[2] for s in sprites) * scale + gap
    rows = (len(sprites) + per_row - 1) // per_row
    W = per_row * cw + gap
    H = rows * chh + gap
    canvas = bytearray(W * H * 4)
    for i in range(W * H):
        canvas[i * 4] = bg[0]
        canvas[i * 4 + 1] = bg[1]
        canvas[i * 4 + 2] = bg[2]
        canvas[i * 4 + 3] = 255
    for idx, (cell, w, h) in enumerate(sprites):
        big = upscale(cell, w, h, scale)
        ox = gap + (idx % per_row) * cw
        oy = gap + (idx // per_row) * chh
        for y in range(h * scale):
            for x in range(w * scale):
                s = (y * w * scale + x) * 4
                if big[s + 3] == 0:
                    continue
                d = ((oy + y) * W + ox + x) * 4
                canvas[d:d + 4] = big[s:s + 4]
    write_png(path, W, H, canvas)


def main():
    spec_path = sys.argv[1]
    with open(spec_path, "r", encoding="utf-8") as f:
        spec = json.load(f)
    W, H, rgba = read_png(spec["source"])
    cols = spec["grid"]["cols"]
    rows = spec["grid"]["rows"]
    out_dir = spec["outDir"]
    tol = spec.get("tol", 46)
    resample = spec.get("resample", "area")
    palette = PALETTE + [hex_rgb(h) for h in spec.get("extraPalette", [])]
    cells = spec["cells"]
    if len(cells) != cols * rows:
        raise ValueError("cells 数量与 grid 不符")

    prepared = []
    for idx, c in enumerate(cells):
        if "rect" in c:
            # 显式指定源图矩形（带标题栏 / 边框 / 标签的图不能用等分网格切）
            x0, y0, x1, y1 = [int(v) for v in c["rect"]]
        else:
            col = idx % cols
            row = idx // cols
            x0 = col * W // cols
            x1 = (col + 1) * W // cols
            y0 = row * H // rows
            y1 = (row + 1) * H // rows
        cw, chh = x1 - x0, y1 - y0
        cell = bytearray(cw * chh * 4)
        for y in range(chh):
            src = ((y0 + y) * W + x0) * 4
            cell[y * cw * 4:(y + 1) * cw * 4] = rgba[src:src + cw * 4]
        mode = c.get("mode", "key_fit")
        info = {"id": c["id"], "mode": mode, "tw": c["w"], "th": c["h"], "group": c.get("group"),
                "resample": c.get("resample", resample), "offset": c.get("offset")}
        if mode.startswith("key"):
            cell, bgc = key_bg(cell, cw, chh, c.get("tol", tol))
            info["bg"] = bgc
        prepared.append((info, cell, cw, chh))

    # 同组求并集外接框（角色动画帧）
    unions = {}
    for info, cell, cw, chh in prepared:
        g = info["group"]
        if g:
            b = bbox(cell, cw, chh)
            if b:
                if g in unions:
                    u = unions[g]
                    unions[g] = (min(u[0], b[0]), min(u[1], b[1]), max(u[2], b[2]), max(u[3], b[3]))
                else:
                    unions[g] = b

    sprites = []
    for info, cell, cw, chh in prepared:
        mode = info["mode"]
        tw, th = info["tw"], info["th"]
        if mode == "opaque_fill":
            out = box_resize(cell, cw, chh, tw, th)
        elif mode == "key_fill":
            if info["group"] and info["group"] in unions:
                cell, cw, chh = crop(cell, cw, chh, unions[info["group"]])
            if info.get("resample") == "dominant":
                out = dominant_resize(cell, cw, chh, tw, th)
            else:
                out = box_resize(cell, cw, chh, tw, th)
        else:  # key_fit
            b = bbox(cell, cw, chh)
            if b is None:
                b = (0, 0, cw, chh)
            cell, cw, chh = crop(cell, cw, chh, b)
            out = fit_into(cell, cw, chh, tw, th)
        out = quantize(out, tw, th, palette=palette)
        if info.get("offset"):
            out = shift_canvas(out, tw, th, int(info["offset"][0]), int(info["offset"][1]))
        path = os.path.join(out_dir, info["id"] + ".png")
        write_png(path, tw, th, out)
        sprites.append((out, tw, th))
        print("%-18s %-12s %dx%d  bg=%s" % (info["id"], mode, tw, th, info.get("bg")))

    if spec.get("sheet"):
        make_sheet(sprites, spec["sheet"], scale=spec.get("scale", 8))
        print("预览图：" + spec["sheet"])


if __name__ == "__main__":
    main()
