import sys, collections
sys.path.insert(0, "./tools")
import pixelize as P
for fid in ["player_00", "player_02", "player_08", "player_09"]:
    w, h, px = P.read_png("./JingDeng/Assets/Resources/Art/" + fid + ".png")
    c2 = collections.Counter()
    for i in range(0, len(px), 4):
        if px[i+3] == 0: continue
        c2["#%02X%02X%02X" % (px[i], px[i+1], px[i+2])] += 1
    print(fid, c2.most_common(14))
