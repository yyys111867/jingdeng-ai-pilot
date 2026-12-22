import sys, collections
sys.path.insert(0, "./tools")
import pixelize as P

W, H, rgba = P.read_png("./art-src/jd-player.png")
cols, rows, tw, th, tol = 5, 2, 16, 24, 60
cells = []
for idx in range(cols*rows):
    c = idx % cols; r = idx // cols
    x0 = c * W // cols; x1 = (c+1) * W // cols
    y0 = r * H // rows; y1 = (r+1) * H // rows
    cw, ch = x1-x0, y1-y0
    cell = bytearray(cw*ch*4)
    for y in range(ch):
        src = ((y0+y)*W + x0)*4
        cell[y*cw*4:(y+1)*cw*4] = rgba[src:src+cw*4]
    cell, _ = P.key_bg(cell, cw, ch, tol)
    cells.append((cell, cw, ch))
# union bbox
u = None
for cell, cw, ch in cells:
    b = P.bbox(cell, cw, ch)
    u = b if u is None else (min(u[0],b[0]), min(u[1],b[1]), max(u[2],b[2]), max(u[3],b[3]))
print("union", u, "crop", u[2]-u[0], u[3]-u[1])

def mode_resize(cell, w, h, tw, th, bin_shift=4):
    out = bytearray(tw*th*4)
    for oy in range(th):
        sy0 = oy*h//th; sy1 = max(sy0+1, (oy+1)*h//th)
        for ox in range(tw):
            sx0 = ox*w//tw; sx1 = max(sx0+1, (ox+1)*w//tw)
            buckets = {}
            for sy in range(sy0, sy1):
                for sx in range(sx0, sx1):
                    i = (sy*w+sx)*4
                    a = cell[i+3]
                    if a == 0: continue
                    key = (cell[i]>>bin_shift, cell[i+1]>>bin_shift, cell[i+2]>>bin_shift)
                    b = buckets.get(key)
                    if b is None: buckets[key] = [cell[i], cell[i+1], cell[i+2], 1]
                    else: b[0]+=cell[i]; b[1]+=cell[i+1]; b[2]+=cell[i+2]; b[3]+=1
            o = (oy*tw+ox)*4
            if not buckets:
                continue
            best = max(buckets.values(), key=lambda v: v[3])
            out[o] = best[0]//best[3]; out[o+1] = best[1]//best[3]; out[o+2] = best[2]//best[3]; out[o+3] = 255
    return out

def full_alpha(cell, w, h, tw, th, bin_shift):
    raw = mode_resize(cell, w, h, tw, th, bin_shift)
    for oy in range(th):
        for ox in range(tw):
            o = (oy*tw+ox)*4
            if raw[o+3] == 0: continue
            # coverage check: fraction of opaque source pixels in block
            sy0 = oy*h//th; sy1 = max(sy0+1, (oy+1)*h//th)
            sx0 = ox*w//tw; sx1 = max(sx0+1, (ox+1)*w//tw)
            n = 0; na = 0
            for sy in range(sy0, sy1):
                for sx in range(sx0, sx1):
                    n += 1
                    if cell[(sy*w+sx)*4+3] > 0: na += 1
            if na * 2 < n: raw[o+3] = 0
    return raw

ext = list(P.PALETTE) + [(112,120,240),(64,80,184),(32,44,112),(40,60,120)]
for name, pal, bs in [("mode44", P.PALETTE, 4), ("mode44b3", P.PALETTE, 3), ("ext", ext, 4)]:
    sprites = []
    for idx, (cell, cw, ch) in enumerate(cells):
        cc, ww, hh = P.crop(cell, cw, ch, u)
        out = full_alpha(cc, ww, hh, tw, th, bs)
        # quantize to palette
        old = P.PALETTE
        P.PALETTE = pal
        out = P.quantize(out, tw, th)
        P.PALETTE = old
        sprites.append((out, tw, th))
    P.make_sheet(sprites, "./tools/art-preview/player-" + name + ".png", scale=8)
print("done")
