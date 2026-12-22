import sys, collections
sys.path.insert(0, "./tools")
import pixelize as P
for i in range(10):
    fid = "player_%02d" % i
    w, h, px = P.read_png("./JingDeng/Assets/Resources/Art/" + fid + ".png")
    red = 0; maxb = 0; maxc = None; ys = []; purple = 0
    for y in range(h):
        for x in range(w):
            k = (y*w+x)*4
            if px[k+3] == 0: continue
            r,g,b = px[k], px[k+1], px[k+2]
            ys.append(y)
            if r > 140 and g < 110 and b < 100: red += 1
            if r > 120 and b > 160 and g < 120: purple += 1
            s = r+g+b
            if s > maxb: maxb = s; maxc = (r,g,b)
    print(fid, "red=%d purple=%d max=%s y=[%d..%d]" % (red, purple, maxc, min(ys), max(ys)))
