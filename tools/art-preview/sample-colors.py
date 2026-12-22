# -*- coding: utf-8 -*-
import sys
sys.path.insert(0, "tools")
import pixelize
W, H, px = pixelize.read_png(sys.argv[1])
print("size", W, H)
pts = [(10,10), (300,300), (1776,592), (2900,500), (1776,60), (1776,1150), (600,1000)]
for (x, y) in pts:
    i = (y * W + x) * 4
    print((x, y), px[i], px[i+1], px[i+2], px[i+3])
# 每隔 40 px 采样一行的主色，快速看版面
from collections import Counter
c = Counter()
for y in range(0, H, 20):
    for x in range(0, W, 20):
        i = (y * W + x) * 4
        c[(px[i] >> 3, px[i+1] >> 3, px[i+2] >> 3)] += 1
print("top colors:", c.most_common(8))
