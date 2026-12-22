# -*- coding: utf-8 -*-
"""一次性工具：找出生成图里品红面板的实际矩形（带标题栏/边框/标签的图不能用等分网格切）。"""
import sys
sys.path.insert(0, "tools")
import pixelize

src = sys.argv[1]
ref = tuple(int(v) for v in sys.argv[2].split(","))
tol = int(sys.argv[3]) if len(sys.argv) > 3 else 70
W, H, px = pixelize.read_png(src)
colcount = [0] * W
rowcount = [0] * H
tol2 = tol * tol * 3
for y in range(H):
    base = y * W * 4
    for x in range(W):
        i = base + x * 4
        dr = px[i] - ref[0]; dg = px[i + 1] - ref[1]; db = px[i + 2] - ref[2]
        if dr * dr + dg * dg + db * db <= tol2:
            colcount[x] += 1
            rowcount[y] += 1

def bands(counts, thresh):
    out = []
    start = -1
    for i, c in enumerate(counts):
        if c >= thresh and start < 0:
            start = i
        elif c < thresh and start >= 0:
            out.append((start, i))
            start = -1
    if start >= 0:
        out.append((start, len(counts)))
    return [b for b in out if b[1] - b[0] > 20]

cb = bands(colcount, max(8, H // 40))
rb = bands(rowcount, max(8, W // 40))
print("size", W, H)
print("cols", cb)
print("rows", rb)
