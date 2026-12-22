# -*- coding: utf-8 -*-
"""把 Assets/Resources/Art 下已量化的精灵拼成一张总预览图（放大 8 倍）。"""
import os
import sys
sys.path.insert(0, "tools")
import pixelize

ART = "JingDeng/Assets/Resources/Art"
ORDER = [
    "tile_wall", "tile_platform", "tile_ladder", "tile_door",
    "item_cup_half", "item_saucer", "item_spool", "item_oil_pot", "item_tray_wood", "item_wick",
    "item_thimble", "item_scissors", "item_sewing_box", "item_rattle",
    "item_whistle", "item_kite", "item_horse", "item_tea_tin",
    "rock", "dust", "water",
    "player_00", "player_01", "player_02", "player_03", "player_04",
    "player_05", "player_06", "player_07", "player_08", "player_09",
]
sprites = []
for name in ORDER:
    path = os.path.join(ART, name + ".png")
    if not os.path.exists(path):
        print("缺少", path)
        continue
    w, h, px = pixelize.read_png(path)
    sprites.append((px, w, h))
    print("%-16s %dx%d" % (name, w, h))
pixelize.make_sheet(sprites, "tools/art-preview/all.png", scale=8, gap=4)
print("预览图：tools/art-preview/all.png")
