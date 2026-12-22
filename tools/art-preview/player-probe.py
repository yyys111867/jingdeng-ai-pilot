import sys, os
sys.path.insert(0, r"./\tools")
import pixelize
W, H, rgba = pixelize.read_png(r"./\art-src\jd-player.png")
print("size", W, H)
cols, rows = 5, 2
for r in range(rows):
    for c in range(cols):
        x0 = c * W // cols; x1 = (c + 1) * W // cols
        y0 = r * H // rows; y1 = (r + 1) * H // rows
        cw, ch = x1 - x0, y1 - y0
        cell = bytearray(cw * ch * 4)
        for y in range(ch):
            src = ((y0 + y) * W + x0) * 4
            cell[y * cw * 4:(y + 1) * cw * 4] = rgba[src:src + cw * 4]
        k, bgc = pixelize.key_bg(cell, cw, ch, 60)
        b = pixelize.bbox(k, cw, ch)
        print("r%d c%d cell=(%d,%d,%d,%d) bg=%s bbox=%s w=%d h=%d" % (r, c, x0, y0, x1, y1, bgc, b, (b[2]-b[0]) if b else 0, (b[3]-b[1]) if b else 0))
