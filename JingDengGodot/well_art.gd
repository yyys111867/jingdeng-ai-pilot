extends Node2D

# New wells have moving scenery between the back wall and the walkable ledges.
const _WELL_WIND_PHASE: float = preload("res://dive.gd").WIND_PHASE

var _well_pixels: Image
var _well_cache: ImageTexture
var _well_foreground: ImageTexture
var _well_level: int = -1
var _well_layout: Array[Rect2] = []
var _well_rng: RandomNumberGenerator = RandomNumberGenerator.new()


func _well_ink(rgb: int) -> Color:
	return Color.hex((rgb << 8) | 255)


func _well_box(x: int, y: int, w: int, h: int, rgb: int) -> void:
	var left: int = maxi(x, 0)
	var top: int = maxi(y, 0)
	var right: int = mini(x + w, 480)
	var bottom: int = mini(y + h, 270)
	if right > left and bottom > top:
		_well_pixels.fill_rect(Rect2i(left, top, right - left, bottom - top), _well_ink(rgb))


func _well_moss(x: int, y: int, w: int) -> void:
	for i in range(w):
		var depth: int = _well_rng.randi_range(1, 4)
		_well_box(x + i, y, 1, depth, 0x234043)
		_well_box(x + i, y - (i % 3), 1, 2, 0x41605a)
		if i % 6 == 1:
			_well_box(x + i, y - 2, 2, 1, 0x67836b)


func _well_vine(x: int, y: int, length: int) -> void:
	var side: int = 1
	for i in range(length):
		if i % 7 == 0:
			x += _well_rng.randi_range(-1, 1)
		_well_box(x, y + i, 1, 1, 0x274344)
		if i % 5 == 1:
			_well_box(x + mini(0, 3 * side), y + i, 4, 1, 0x31534e)
			_well_box(x + side * 2, y + i + 1, 2, 2, 0x24443f)
			_well_box(x + side * 2, y + i, 1, 1, 0x507066)
			side = -side


func _well_window(x: int, y: int, lit: bool) -> void:
	# Recessed lattice, stepped stone arch, chipped sill.
	_well_box(x - 3, y + 3, 24, 21, 0x101e2b)
	_well_box(x - 2, y, 22, 21, 0x1c303c)
	_well_box(x, y - 2, 18, 2, 0x243b47)
	_well_box(x, y, 18, 20, 0x08151f)
	_well_box(x + 1, y + 2, 16, 16, 0x142934)
	for row in range(2):
		for col in range(3):
			var px: int = x + 2 + col * 5
			var py: int = y + 3 + row * 8
			_well_box(px, py, 4, 7, 0x315261 if lit else 0x0b1a25)
			if lit:
				_well_box(px, py + 3, 4, 4, 0x456874 if row == 0 else 0x385964)
				_well_box(px, py, 1, 7, 0x254755)
	_well_box(x - 4, y + 20, 26, 4, 0x0b1921)
	_well_box(x - 4, y + 20, 25, 1, 0x345160)
	_well_box(x - 1, y + 21, 19, 1, 0x1c3542)


func _well_eave(x: int, y: int, side: int, width: int) -> void:
	# Heavy rafters behind a gently upturned row of glazed clay tiles.
	for offset in [12, 45]:
		var post: int = x + side * int(offset)
		_well_box(post - 4, y + 2, 9, 62, 0x0b1822)
		_well_box(post - 2, y + 7, 5, 52, 0x232931)
		_well_box(post + 1, y + 9, 1, 40, 0x363439)
		for j in range(12):
			_well_box(post + j * side, y + 20 - j, 3, 4, 0x16232c)
		_well_box(post - 7, y + 8, 15, 4, 0x303139)
		_well_box(post - 5, y + 13, 11, 2, 0x3d393b)
	var left: int = x if side > 0 else x - width
	_well_box(left, y + 1, width, 8, 0x08151f)
	_well_box(left, y + 5, width, 2, 0x293039)
	for n in range(width):
		var px: int = x + side * n
		var lift: int = maxi(0, n - width + 17)
		var py: int = y - 5 + (n >> 3) - ((lift * lift) >> 5)
		_well_box(px, py - 4, 1, 9, 0x0b1925)
		_well_box(px, py - 4, 1, 5, 0x233b49 if n % 6 < 4 else 0x162c39)
		_well_box(px, py - 4, 1, 1, 0x39515e)
		_well_box(px, py + 2, 1, 1, 0x2e4652)
		if n % 6 == 2:
			_well_box(px, py + 3, 1, 1, 0x43606a)
	_well_vine(x + side * (width - 13), y + 5, 24)
	_well_vine(x + side * (width - 20), y + 6, 13)


func _well_masonry(side: int) -> void:
	for row in range(19):
		var py: int = row * 15 - 4
		var width: int = _well_rng.randi_range(10, 16)
		var px: int = 0 if side > 0 else 480 - width
		_well_box(px, py, width, 15, 0x060f19)
		_well_box(px, py + 1, width, 12, 0x162736)
		_well_box(px, py + 1, width, 1, 0x314858)
		var edge: int = width - 1 if side > 0 else px
		_well_box(edge, py + 2, 1, 9, 0x2a414c)
		_well_box(edge - side * 3, py + 4, 2, 7, 0x1d303f)
		if row % 4 == 1:
			_well_moss(px, py, width)
			_well_vine(edge, py, _well_rng.randi_range(21, 41))


func _well_slab(slab: Rect2) -> void:
	var x: int = roundi(slab.position.x)
	var y: int = roundi(slab.position.y)
	var w: int = roundi(slab.size.x)
	var h: int = roundi(slab.size.y)
	_well_box(x + 2, y + 3, w - 4, h + 2, 0x09151e)
	_well_box(x, y, w, h, 0x0a1820)
	_well_box(x + 1, y + h - 3, w - 2, 2, 0x372f2b)
	var start: int = 0
	while start < w:
		var size: int = mini(w - start, _well_rng.randi_range(13, 23))
		if w - start - size < 7:
			size = w - start
		var px: int = x + start
		var stone: int = 0x3b505c if _well_rng.randf() < 0.5 else 0x364753
		_well_box(px, y, size - 1, h - 3, stone)
		_well_box(px, y + 1, size - 1, 2, 0x566b71)
		_well_box(px, y, size - 1, 1, 0x91a89d)
		_well_box(px + 2, y, size >> 2, 1, 0xb3c2a7)
		_well_box(px + size - 3, y + 3, 2, h - 6, 0x283946)
		_well_box(px + 1, y + h - 4, size - 4, 1, 0x1d2f3c)
		_well_box(px + 3, y + 4, 3, 1, 0x526368)
		if size > 11 and _well_rng.randf() < 0.46:
			_well_moss(px + 3, y + 1, _well_rng.randi_range(3, 7))
		start += size
	if w >= 32:
		for px in [x + 5, x + w - 11]:
			_well_box(int(px), y + h - 3, 6, 5, 0x192127)
			_well_box(int(px) + 1, y + h - 3, 4, 3, 0x544337)
			_well_box(int(px) + 2, y + h - 2, 2, 1, 0x806951)
		if _well_rng.randf() < 0.55:
			_well_vine(x + w - 6, y + h + 1, _well_rng.randi_range(7, 17))


func _bridge() -> void:
	for x in range(82,400):
		var u := (x-82)/318.0
		var height := roundi(sin(PI*u)*49)
		for y in [65,89]:
			_well_box(x,y+height,1,2,0x443c40)
		if x%12 == 0:
			_well_box(x,65+height,2,25,0x443c40)
			_well_box(x,90+height,10,4,0x393038)
	for x in [78,396]:
		_well_box(x,38,8,91,0x27313d)
		_well_box(x+2,39,2,88,0x4b4341)
		_well_box(x-2,57,12,4,0x68503a)

func _bronze_bell() -> void:
	for x in [219,255]:
		for y in range(22,87,6):
			_well_box(x,y,4,5,0x443742)
			_well_box(x+1,y+1,2,3,0x181d2d)
			_well_box(x+2,y+4,1,3,0x5a4850)
	for y in range(55):
		var half := 24 + roundi(pow(float(y)/54,3)*8)
		if y < 10:
			half -= 10-y
		_well_box(239-half,85+y,2*half,1,0x433442)
		_well_box(240-half,85+y,6,1,0x5a4545)
		_well_box(233+half,85+y,6,1,0x2c2637)
		if y in [7,11,38,41,49,53]:
			_well_box(238-half,85+y,2*half+2,2,0x6a5248)
	for y in range(-9,10):
		var half := 9-absi(y)
		_well_box(239-half,110+y,2*half+1,1,0x705144)
		_well_box(239-half,110+y,half,1,0x433442)
	_well_box(235,140,8,8,0x6a5248)
	_well_box(238,148,2,26,0x6b3540)
	_well_box(236,174,6,14,0x743443)


func _well_disk(cx: int, cy: int, radius: int, ink: int) -> void:
	for dy in range(-radius, radius + 1):
		var span: int = floori(sqrt(float(radius * radius - dy * dy)))
		_well_box(cx - span, cy + dy, 2 * span + 1, 1, ink)


func _well_crystal(x: int, base: int, length: int, width: int, lean: int) -> void:
	# A split ridge, sloping cap and two interrupted veins in each ice prism.
	for i in range(length):
		var u: float = float(i) / length
		var tip: float = clampf((u - 0.68) / 0.32, 0.0, 1.0)
		var cx: int = x + roundi(lean * u)
		var half: int = maxi(1, roundi(width * (1.0 - tip)))
		var cut: int = roundi(half * (0.65 - u * 0.3))
		var y: int = base - i
		_well_box(cx - half, y, 2 * half, 1, 0x1a385b)
		_well_box(cx - half, y, cut + half, 1, 0x265478 if i % 25 < 20 else 0x295b7c)
		_well_box(cx - half, y, 1, 1, 0x497d9a)
		_well_box(cx + cut, y, 1, 1, 0x3a85aa)
		if u >= 0.68:
			_well_box(cx - half, y, half, 1, 0x4186a5)
			_well_box(cx - half, y, 1, 1, 0x82c4d4)
		if (u > 0.28 and u < 0.49) or (u > 0.56 and u < 0.67):
			_well_box(cx - half + 3, y, 1, 1, 0x42769a)


func _well_frost() -> void:
	for i in range(6):
		_well_disk(247, 153, 107 - 14 * i, 0x102337 + 0x010307 * i)
	for x in range(22, 462, 7):
		var ridge: int = roundi(12.0 + 18.0 * sin(x * 0.04) + 7.0 * cos(x * 0.07))
		_well_box(x, 194 + ridge, 7, 74, 0x0b1d2e)
		if x % 3 == 0:
			_well_crystal(x, 220, _well_rng.randi_range(15, 48), 6, _well_rng.randi_range(-9, 9))
	_well_crystal(221, 210, 96, 14, -42)
	_well_crystal(264, 201, 110, 17, 33)
	_well_crystal(234, 202, 143, 22, 10)
	_well_crystal(257, 215, 79, 14, -4)
	_well_crystal(218, 218, 59, 12, -24)
	_well_crystal(286, 221, 67, 10, 29)
	for x in range(16, 467, 9):
		var length: int = _well_rng.randi_range(7, 39)
		if x < 90 or x > 380:
			length += _well_rng.randi_range(4, 22)
		for i in range(length):
			var width: int = maxi(1, roundi(7.0 * (1.0 - float(i) / length)))
			_well_box(x - width, 25 + i, width * 2, 1, 0x1f415c)
			_well_box(x - width, 25 + i, width, 1, 0x2d5a74)
			_well_box(x - width, 25 + i, 1, 1, 0x5489a4)
		_well_box(x - 1, 25 + length, 1, 2, 0x6cacc4)


func _well_wind_gate() -> void:
	# Carved circular opening with distant mountain silhouettes in three planes.
	_well_disk(240, 128, 103, 0x0a1c25)
	_well_disk(240, 128, 100, 0x38505a)
	_well_disk(240, 128, 98, 0x20343e)
	_well_disk(240, 128, 94, 0x0b1d27)
	for x in range(149, 332):
		var dx: int = x - 240
		var span: int = floori(sqrt(float(91 * 91 - dx * dx)))
		var mountain: int = 127 + roundi(19.0 * sin(x * 0.068) + 11.0 * cos(x * 0.13))
		var near: int = 163 + roundi(20.0 * cos(x * 0.054) + 8.0 * sin(x * 0.18))
		var top: int = 128 - span
		var bottom: int = 128 + span
		_well_box(x, top, 1, bottom - top, 0x213d4b)
		for band in range(7):
			var y: int = maxi(top, 51 + 10 * band)
			_well_box(x, y, 1, bottom - y, 0x24424e + 0x030402 * band)
		_well_box(x, maxi(top, mountain), 1, bottom - maxi(top, mountain), 0x244451)
		_well_box(x, maxi(top, near), 1, bottom - maxi(top, near), 0x172f3c)
	for px in [72, 408]:
		var x: int = int(px)
		_well_box(x - 3, 42, 7, 70, 0x242c34)
		_well_box(x - 1, 42, 2, 70, 0x54483d)
		_well_box(x - 5, 44, 11, 3, 0x856747)
		_well_box(x - 4, 50, 9, 3, 0x66533f)
	for x in range(72, 409):
		var drop: int = roundi(31.0 * sin((x - 72) * PI / 336.0))
		_well_box(x, 49 + drop, 1, 1, 0x705e4a)


func _well_pagoda(x: int, base: int, floors: int) -> void:
	_well_box(x - 9, base - floors * 14, 19, floors * 14, 0x160f20)
	for i in range(floors):
		var y: int = base - 9 - i * 14
		var half: int = 23 - 2 * i
		for j in range(-half, half + 1):
			var u: float = float(absi(j)) / half
			var lift: int = roundi(7.0 * pow(1.0 - u, 2.0) + 3.0 * pow(u, 7.0))
			_well_box(x + j, y - lift, 1, lift + 2, 0x170f1c)
			_well_box(x + j, y - lift, 1, 1, 0x5f3041)
		for j in range(-6, 7, 4):
			_well_box(x + j, y + 3, 2, 3, 0x6a3435)
	_well_box(x, base - floors * 14 - 19, 1, 19, 0x160f20)
	_well_box(x - 1, base - floors * 14 - 13, 3, 6, 0x160f20)


func _well_eclipse() -> void:
	# A dim corona and offset shadow leave a narrow, broken vermilion crescent.
	for i in range(9):
		_well_disk(236, 102, 93 - i * 6, 0x25192a + 0x060101 * i)
	_well_disk(236, 102, 44, 0x87333d)
	_well_disk(236, 102, 42, 0xbe503f)
	_well_disk(236, 102, 40, 0xd97852)
	_well_disk(239, 99, 39, 0x321729)
	_well_disk(240, 98, 37, 0x1c1123)
	for i in range(14):
		var x: int = _well_rng.randi_range(145, 295)
		var y: int = _well_rng.randi_range(115, 162)
		_well_box(x, y, _well_rng.randi_range(18, 66), 1 + i % 2, 0x532333)
	for x in range(16, 466, 4):
		var ridge: int = 192 + roundi(8.0 * cos(x * 0.09) - 19.0 * cos(x * 0.038))
		_well_box(x, ridge, 4, 80, 0x170f20)
	_well_pagoda(304, 183, 5)
	_well_pagoda(162, 184, 3)
	for side in [-1, 1]:
		for i in range(115):
			var x: int = 240 + int(side) * (230 - i)
			var y: int = 86 - (i >> 2) + roundi(6.0 * sin(0.07 * i)) + int(side) * 8
			_well_box(x, y, 2, 2 + ((115 - i) >> 4), 0x150f1d)
			if i % 11 == 4:
				for j in range(12):
					_well_box(x - int(side) * j, y - j, 2, 2, 0x1a1020)
				for j in range(15):
					var leaf_x: int = x + _well_rng.randi_range(-16, 10)
					var leaf_y: int = y + _well_rng.randi_range(-19, -5)
					_well_box(leaf_x, leaf_y, 3 + j % 5, 2 + j % 3, 0x592035 + 0x100505 * (j % 3))


func _well_build(slabs: Array[Rect2], level: int) -> void:
	_well_rng.seed = 53571
	_well_level = level
	_well_layout = slabs.duplicate()
	_well_pixels = Image.create_empty(480, 270, false, Image.FORMAT_RGBA8)
	_well_pixels.fill(_well_ink(0x091620))
	for row in range(24):
		var py: int = row * 12 - 4
		var px: int = -_well_rng.randi_range(1, 28)
		while px < 480:
			var size: int = _well_rng.randi_range(19, 36)
			var shade: int = _well_rng.randi_range(0, 4)
			var brick: int = 0x0e1f2c + shade * 0x010101
			if level == 3:
				brick += 0x00040b
			elif level == 5:
				brick = 0x221626 + shade * 0x010101
			_well_box(px, py, size - 1, 11, brick)
			_well_box(px + 1, py, size - 3, 1, brick + 0x020405)
			_well_box(px + 1, py + 9, size - 4, 2, brick - 0x020304)
			if shade == 1:
				_well_box(px + 5, py + 3, 7, 2, brick + 0x020405)
				_well_box(px + 13, py + 6, 2, 1, brick + 0x030506)
			px += size

	if level < 3:
		if level == 1:
			_bridge()
		elif level == 2:
			_bronze_bell()
		_well_window(92, 60, true)
		_well_window(362, 92, false)
		_well_window(268, 156, false)
		_well_window(54, 198, false)
		_well_eave(0, 69, 1, 76)
		_well_eave(479, 115, -1, 91)
		_well_eave(0, 207, 1, 89)
		_well_moonlight()
	else:
		match level:
			3:
				_well_frost()
			4:
				_well_eave(0, 100, 1, 87)
				_well_eave(479, 100, -1, 87)
				_well_wind_gate()
			5:
				_well_eclipse()
		_well_cache = ImageTexture.create_from_image(_well_pixels)
		_well_pixels = Image.create_empty(480, 270, false, Image.FORMAT_RGBA8)
		_well_pixels.fill(Color.TRANSPARENT)
	_well_masonry(1)
	_well_masonry(-1)
	for x in range(14, 480, 31):
		_well_box(x, 18, 30, 11, 0x0b1820)
		_well_box(x + 2, 22, 26, 5, 0x203543)
		if level < 3:
			_well_vine(x + 4, 26, _well_rng.randi_range(6, 29))
	for slab in slabs:
		_well_slab(slab)
	if level < 3:
		_well_cache = ImageTexture.create_from_image(_well_pixels)
		_well_foreground = null
	else:
		_well_foreground = ImageTexture.create_from_image(_well_pixels)
	_well_pixels = null


func _well_moonlight() -> void:
	# Moonlight fades out well before the flooded floor. The stepped edges
	# track the pixel grid, even when the viewport is enlarged.
	var moon: Color = _well_ink(0x6695a4)
	for y in range(206):
		var fade: float = pow(1.0 - float(y) / 206.0, 1.7)
		var edge: int = 18 + (y >> 1)
		for x in range(edge, edge + 131):
			var dx: int = x - edge
			var intensity: float = 0.08
			if dx < 26 or (dx >= 41 and dx < 98):
				intensity = 0.27
			elif dx > 103 and dx < 112:
				intensity = 0.20
			var color: Color = _well_pixels.get_pixel(x, y).lerp(moon, intensity * fade)
			_well_pixels.set_pixel(x, y, color)


func _well_flurries(t: float) -> void:
	for i in range(52):
		var x: int = (i * 97) % 480 + roundi(sin(t * 0.9 + i) * 7.0)
		var y: int = 24 + floori(fposmod(i * 47.0 + t * (6.0 + i % 7), 224.0))
		var alpha: float = 0.30 + 0.15 * sin(t * 1.7 + i)
		draw_rect(Rect2(x, y, 1 + i % 2, 1), Color(0.65, 0.88, 1.0, alpha))
	for tip in [Vector2(244, 60), Vector2(297, 92), Vector2(179, 115), Vector2(253, 137)]:
		var p: Vector2 = tip
		var sparkle: float = pow(maxf(0.0, sin(t * 2.7 + p.x)), 10.0)
		var tint: Color = Color(0.68, 0.94, 1.0, sparkle * 0.82)
		draw_rect(Rect2(p.x - 2, p.y, 5, 1), tint)
		draw_rect(Rect2(p.x, p.y - 3, 1, 7), tint)


func _well_wind(t: float) -> void:
	var gust: float = t * PI / _WELL_WIND_PHASE
	for i in range(9):
		var x: int = 163 + floori(fposmod(i * 39.0 - 10.0 * cos(gust), 127.0))
		var y: int = 90 + (i * 23) % 49
		var alpha: float = 0.22 * clampf(minf(x - 163, 290 - x) / 19.0, 0.0, 1.0)
		var mist: Color = Color(0.64, 0.79, 0.79, alpha)
		draw_rect(Rect2(x, y, 31, 2), mist)
		draw_rect(Rect2(x + 7, y - 2, 16, 2), mist)
		draw_rect(Rect2(x + 14, y - 4, 7, 2), mist)
		draw_rect(Rect2(x + 18, y + 3, 21, 1), mist)
	# Bands of fabric follow the sagging cord. Only the loose edges can move.
	var dyes: Array[int] = [0x824d43, 0x506783, 0x937348, 0x39716b, 0x857d6c]
	for i in range(17):
		var x: int = 80 + 20 * i
		var y: int = 50 + roundi(31.0 * sin((x - 72) * PI / 336.0))
		var dye: Color = _well_ink(dyes[i % dyes.size()])
		for j in range(5):
			var wave: int = roundi(j * (1.1 * sin(gust) + 0.38 * sin(t * 3.2 + x * 0.048 - j * 0.7)))
			var width: int = 10 - j
			draw_rect(Rect2(x + wave, y + j * 3, width, 3), dye)
			draw_rect(Rect2(x + wave + width - 2, y + j * 3, 2, 3), dye.darkened(0.22))
			if j == 1 or j == 3:
				draw_rect(Rect2(x + wave + 1, y + j * 3, width - 3, 1), dye.lightened(0.18))


func _well_falling_leaves(t: float, danger: float) -> void:
	var drift: float = -19.0 * cos(t * PI / _WELL_WIND_PHASE)
	for i in range(21):
		var phase: float = t * 1.9 + i * 2.7
		var x: int = floori(fposmod(i * 121.0 + drift + sin(phase) * 5.0, 480.0))
		var y: int = 27 + floori(fposmod(i * 37.0 + t * (7.0 + i % 5), 215.0))
		var tilt: int = roundi(sin(phase))
		var leaf: Color = Color(0.70, 0.22, 0.18, 0.42 + 0.17 * sin(phase) + 0.1 * danger)
		draw_rect(Rect2(x, y, 3, 1), leaf)
		draw_rect(Rect2(x + 1 + tilt, y - 1, 1, 3), leaf)
		draw_rect(Rect2(x + 2 + tilt, y + 1, 1, 1), leaf)


func paint_back(slabs: Array[Rect2], t: float, danger: float, level: int) -> void:
	if _well_cache == null or _well_level != level or _well_layout != slabs:
		_well_build(slabs, level)
	var tint := Color.WHITE
	if level == 1:
		tint = Color(0.9,1.15,1.0)
	elif level == 2:
		tint = Color(1.38,0.87,1.04)
	draw_texture(_well_cache,Vector2.ZERO,tint)
	if _well_foreground != null:
		match level:
			3:
				_well_flurries(t)
				tint = Color(0.84, 1.10, 1.28)
			4:
				_well_wind(t)
				tint = Color(1.08, 1.06, 0.94)
			5:
				_well_falling_leaves(t, danger)
				tint = Color(1.25, 0.76, 0.88)
		draw_texture(_well_foreground, Vector2.ZERO, tint)
		return
	for i in range(26):
		var x: int = 21 + (i * 79) % 433 + roundi(sin(t * 0.6 + i) * 3.0)
		var y: int = 28 + floori(fposmod(i * 31.0 - t * (1.8 + float(i % 3)), 215.0))
		var alpha: float = 0.18 + 0.12 * sin(t * 1.4 + i)
		draw_rect(Rect2(x, y, 1, 1), Color(0.62, 0.82, 0.84, alpha))
	for i in range(5):
		var phase: float = fposmod(t * (0.33 + 0.016 * i) + i * 0.57, 1.0)
		var x: int = 26 + (i * 157) % 427
		var y: int = 29 + floori(260.0 * phase * phase)
		draw_rect(Rect2(x, y, 1, 3), Color(0.38, 0.65, 0.72, 0.32 + 0.12 * danger))
		draw_rect(Rect2(x, y + 3, 1, 1), Color(0.65, 0.8, 0.81, 0.6))


func paint_water(surface: float, t: float) -> void:
	if surface >= 272.0:
		return
	var top: int = maxi(-3, roundi(surface))
	var water: Color = Color(0.025, 0.16, 0.21, 0.76)
	var edge: Color = _well_ink(0x194554)
	var crest: Color = _well_ink(0x59949b)
	var glint: Color = _well_ink(0x93c6bb)
	match _well_level:
		3:
			water = Color(0.04, 0.17, 0.32, 0.76)
			edge = _well_ink(0x275573)
			crest = _well_ink(0x629ab5)
			glint = _well_ink(0xb5e5ed)
		4:
			edge = _well_ink(0x255257)
			glint = _well_ink(0xa3c4b6)
		5:
			water = Color(0.14, 0.05, 0.14, 0.76)
			edge = _well_ink(0x472338)
			crest = _well_ink(0x97505c)
			glint = _well_ink(0xce7a6a)
	draw_rect(Rect2(0, top + 2, 480, 272 - top), water)
	for x in range(0, 480, 4):
		var y: int = top + roundi(sin(t * 2.3 + x * 0.08) + 0.65 * sin(x * 0.19 - t * 1.6))
		draw_rect(Rect2(x, y, 4, 4), edge)
		draw_rect(Rect2(x, y, 4, 1), crest)
		if sin(x * 0.16 + t * 2.0) > 0.68:
			draw_rect(Rect2(x, y, 4, 1), glint)
	for i in range(46):
		var depth: int = 4 + (i * 13) % 61
		var x: int = (i * 79 + roundi(7.0 * sin(t * 1.5 + i))) % 480
		var alpha: float = 0.30 * (1.0 - depth / 70.0)
		var ripple: Color = Color(glint, alpha) if _well_level >= 3 else Color(0.4, 0.75, 0.77, alpha)
		draw_rect(Rect2(x, top + depth, 3 + i % 9, 1), ripple)
