# -*- coding: utf-8 -*-
import os, sys
sys.path.insert(0, "tools")
import pixelize as p
COL = "JingDeng/Assets/Resources/Art"
groups = {
  "rooms": ["icon_room_relic","icon_room_rock","icon_room_water","icon_room_wind","icon_room_shadow","icon_room_root","icon_room_wick","icon_sub_relic"],
  "wakes": ["icon_wake_rock","icon_wake_water","icon_wake_wind","icon_wake_shadow","icon_wake_root"],
  "memory": ["icon_memory_1","icon_memory_2","icon_memory_3"],
}
for g, ids in groups.items():
    print("==", g)
    for id in ids:
        W,H,px = p.read_png(os.path.join(COL, id + ".png"))
        opaque=0; cols={}; xs=[]; ys=[]; magenta=0; red=0
        for y in range(H):
            for x in range(W):
                i=(y*W+x)*4
                if px[i+3] > 128:
                    opaque+=1; xs.append(x); ys.append(y)
                    r,gg,b = px[i],px[i+1],px[i+2]
                    hx = "%02X%02X%02X" % (r,gg,b)
                    cols[hx]=cols.get(hx,0)+1
                    if r>150 and gg<70 and b>60: magenta+=1
                    if r>100 and gg<80 and b<90: red+=1
        bw = (max(xs)-min(xs)+1) if xs else 0; bh=(max(ys)-min(ys)+1) if ys else 0
        top = sorted(cols.items(), key=lambda kv:-kv[1])[:5]
        print("%-17s %dx%d opaque=%3d bbox=%dx%d magenta=%d red=%2d colors=%2d top=%s" % (id,W,H,opaque,bw,bh,magenta,red,len(cols),",".join("%s:%d"%t for t in top)))
