import sys, collections
sys.path.insert(0, "./tools")
import pixelize
W, H, rgba = pixelize.read_png("./art-src/jd-player.png")
cw, ch = W // 5, H // 2
cnt = collections.Counter()
for y in range(ch):
    for x in range(cw):
        i = (y * W + x) * 4
        r, g, b = rgba[i], rgba[i+1], rgba[i+2]
        if abs(r-181) < 40 and abs(g-18) < 40 and abs(b-120) < 40: continue
        cnt[(r>>4<<4, g>>4<<4, b>>4<<4)] += 1
print("RAW frame0 top colors:")
for c, n in cnt.most_common(16): print(c, n)
for fid in ["player_00", "player_05", "player_09"]:
    w, h, px = pixelize.read_png("./JingDeng/Assets/Resources/Art/" + fid + ".png")
    c2 = collections.Counter()
    for i in range(0, len(px), 4):
        if px[i+3] == 0: continue
        c2[(px[i], px[i+1], px[i+2])] += 1
    print(fid, "colors:", [(k, v) for k, v in c2.most_common(12)])
