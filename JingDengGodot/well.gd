extends "res://well_art.gd"

const Dive = preload("res://dive.gd")
const GOLD := Color("ffc567")
const AQUA := Color("5ff6d7")
const PALE := Color("f5e8c9")
const MUTED := Color("a5bec3")
const RED := Color("ff836a")
const INK := Color("081420")
var well_count: int = Dive.ROOMS.size()
const ICE := Color("a9daff")
var record_path := "user://six-wells.cfg"
var legacy_path := "user://tide.cfg"
var finish := ""
var playing_time := 0.0
var save_failed := false

var run := Dive.new()
var paused := false
var best: Array[int] = []
var fastest: Array[float] = []
var face := SystemFont.new()
var frames: Array[Texture2D] = []
var halo: Texture2D
var flashes: Array[Dictionary] = []
var trail: Array[Vector2] = []
var tones := {}
var music := AudioStreamPlayer.new()
var muted := false
var mouse_aim := false
var pointer := Vector2.ZERO
var hit_flash := 0.0
var new_record := false
var audition := false

func _ready() -> void:
	audition = "--demo-test" in OS.get_cmdline_user_args()
	if DisplayServer.get_name() != "headless" and not audition:
		var area := DisplayServer.screen_get_usable_rect()
		if area.size.x < 1440 or area.size.y < 852:
			get_window().size = Vector2i(960,540)
			get_window().move_to_center()
	texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	face.font_names = PackedStringArray(["Microsoft YaHei UI","Microsoft YaHei","SimHei","Noto Sans CJK SC"])
	face.antialiasing = TextServer.FONT_ANTIALIASING_GRAY
	face.hinting = TextServer.HINTING_NORMAL
	face.font_weight = 550
	for i in 10:
		frames.append(load("res://art/player_%02d.png" % i))
	var pix := Image.create(91,91,false,Image.FORMAT_RGBA8)
	for x in 91:
		for y in 91:
			var a := maxf(0.0,1.0-Vector2(x-45,y-45).length()/45.0)
			pix.set_pixel(x,y,Color(1,1,1,a*a))
	halo = ImageTexture.create_from_image(pix)
	best.resize(well_count)
	fastest.resize(well_count)
	if not audition:
		_load_records()
		var next := best.find(0)
		if next > 0:
			_restart(next)
			if next == 3:
				run.hint("上篇已通关   ·   取芯后碰冰印，可冰封潮水与水鬼 4 秒",4.5)
		elif next == -1:
			paused = true
	add_child(music)
	var track: AudioStreamMP3 = preload("res://art/jd-bgm.mp3")
	track.loop = true
	music.stream = track
	music.volume_db = -16
	if not muted and DisplayServer.get_name() != "headless":
		music.play()
	for spec in [["jump",240,410,0.10],["wick",659,990,0.36],["fly",340,980,0.2],
			["freeze",1160,540,0.51],["land",900,740,0.12],["break",820,320,0.27],["home",523,1046,0.62],
			["hit",168,60,0.24],["lost",330,68,0.65]]:
		var player := AudioStreamPlayer.new()
		add_child(player)
		player.stream = _chime(spec[1],spec[2],spec[3])
		player.volume_db = -7 if spec[0] != "jump" else -14
		tones[spec[0]] = player

func _exit_tree() -> void:
	music.stop()
	music.stream = null
	for player in tones.values():
		player.stop()

func _chime(start: float, end: float, length: float) -> AudioStreamWAV:
	var bytes := PackedByteArray()
	var count := int(22050 * length)
	bytes.resize(count * 2)
	var phase := 0.0
	for i in count:
		var u := float(i)/count
		phase += TAU * lerpf(start,end,u)/22050.0
		var value := (sin(phase) + 0.26*sin(2.01*phase)) * minf(u*26,1) * pow(1-u,2)
		bytes.encode_s16(i*2,roundi(19600 * value))
	var sound := AudioStreamWAV.new()
	sound.format = AudioStreamWAV.FORMAT_16_BITS
	sound.mix_rate = 22050
	sound.data = bytes
	return sound

# 旧版只认识前三口井。在新档中保留两个版本里各井更好的成绩。
func _load_records() -> void:
	for path in [legacy_path,record_path]:
		var file := ConfigFile.new()
		if file.load(path) != OK:
			continue
		for i in (3 if path == legacy_path else well_count):
			var count := clampi(int(file.get_value("haul",str(i),0)),0,3)
			var seconds := maxf(0,float(file.get_value("time",str(i),0.0)))
			if count > best[i] or (count == best[i] and seconds > 0 and (fastest[i] == 0 or seconds < fastest[i])):
				best[i] = count
				fastest[i] = seconds
		muted = bool(file.get_value("options","mute",muted))

func _save() -> void:
	if audition:
		return
	var file := ConfigFile.new()
	for i in well_count:
		file.set_value("haul",str(i),best[i])
		file.set_value("time",str(i),fastest[i])
	file.set_value("options","mute",muted)
	save_failed = file.save(record_path) != OK
	if save_failed:
		push_warning("无法保存本地成绩")

func _restart(level: int) -> void:
	run = Dive.new(level)
	paused = false
	trail.clear()
	flashes.clear()
	hit_flash = 0
	new_record = false
	finish = ""
	mouse_aim = false
	if run.seal != Vector2.ZERO:
		run.hint("取芯后碰冰印，潮水和水鬼停 4 秒" + ("   ·   留意空中侧风" if level == 5 else ""),3.5)
	elif level == 4:
		run.hint("风会改变跳跃落点，看风向借力过井",3.5)

func _dir() -> Vector2:
	return Vector2(int(Input.is_key_pressed(KEY_D) or Input.is_key_pressed(KEY_RIGHT))-int(Input.is_key_pressed(KEY_A) or Input.is_key_pressed(KEY_LEFT)),
		int(Input.is_key_pressed(KEY_S) or Input.is_key_pressed(KEY_DOWN))-int(Input.is_key_pressed(KEY_W) or Input.is_key_pressed(KEY_UP)))

func _aim() -> int:
	if mouse_aim:
		var hovered := _hovered_lamp()
		if hovered >= 0:
			return hovered
	return run.aim(_dir())

func _hovered_lamp() -> int:
	var nearest := -1
	var distance := 27.0
	for i in run.hooks.size():
		var d := pointer.distance_to(run.hooks[i]-Vector2(0,17))
		if d < distance:
			distance = d
			nearest = i
	return nearest

func _input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		pointer = event.position
		if event.relative.length() > 1:
			mouse_aim = true
		return
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		if not paused and run.state == "play":
			mouse_aim = true
			pointer = event.position
			var i := _hovered_lamp()
			if i >= 0:
				run.hook(i)
		return
	if not event is InputEventKey or not event.pressed or event.echo:
		return
	var key: int = event.keycode
	if key == KEY_F11:
		var win := get_window()
		win.mode = Window.MODE_WINDOWED if win.mode == Window.MODE_FULLSCREEN else Window.MODE_FULLSCREEN
		return
	if key == KEY_M:
		muted = not muted
		if muted:
			music.stop()
		else:
			music.play()
		_save()
		return
	if key == KEY_R:
		_restart(run.level)
		return
	if key == KEY_ESCAPE:
		paused = not paused
		return
	if paused or run.state != "play":
		if key >= KEY_1 and key < KEY_1 + well_count:
			_restart(key - KEY_1)
		elif not paused and key in [KEY_E,KEY_ENTER,KEY_SPACE]:
			if run.state == "lost":
				_restart(run.level)
			elif finish == "all":
				paused = true
			else:
				_restart(_next_well())
		return
	match key:
		KEY_SPACE:
			run.buffered = 0.125
		KEY_DOWN,KEY_S:
			mouse_aim = false
			run.drop()
		KEY_E:
			run.use()
			if run.state == "safe":
				_settle()
		KEY_F:
			run.hook(_aim())
		KEY_A,KEY_D,KEY_W,KEY_LEFT,KEY_RIGHT,KEY_UP:
			mouse_aim = false

func _next_well() -> int:
	if finish == "chapter":
		return 3
	if run.level + 1 < well_count:
		return run.level + 1
	return maxi(0,best.find(0))

func _first_clear() -> bool:
	return best[0] > 0 and best[1] > 0 and best[2] > 0

func _settle() -> void:
	var i := run.level
	var first_done := _first_clear()
	var all_done := not best.has(0)
	var perfect: bool = best.min() == 3
	new_record = run.loot > best[i] or (run.loot == best[i] and (fastest[i] <= 0 or run.elapsed < fastest[i]))
	if new_record:
		best[i] = run.loot
		fastest[i] = run.elapsed
		_save()
	if not best.has(0) and (not all_done or i == well_count-1 or (not perfect and best.min() == 3)):
		finish = "all"
	elif _first_clear() and (not first_done or i == 2):
		finish = "chapter"
	playing_time = 0

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and is_node_ready() and not audition and run.state == "play":
		paused = true

func _physics_process(dt: float) -> void:
	if not paused:
		playing_time += dt
		run.tick(dt,_dir().x,Input.is_key_pressed(KEY_SPACE))
		if run.target >= 0:
			trail.push_front(run.pos)
		elif not trail.is_empty():
			trail.pop_back()
		if trail.size() > 8:
			trail.pop_back()
		for fx in flashes:
			fx.age += dt
		while not flashes.is_empty() and flashes[0].age > 0.45:
			flashes.pop_front()
		hit_flash = maxf(0,hit_flash-dt)
		for cue in run.effects:
			if not muted:
				tones[cue].play()
			if cue == "hit":
				hit_flash = 0.26
			if cue != "jump":
				var color := GOLD if cue in ["wick","home"] else (RED if cue in ["hit","lost"] else AQUA)
				flashes.append({"origin":run.pos-Vector2(0,9),"age":0.0,"color":color})
		run.effects.clear()
	queue_redraw()

func _write(x: float, y: float, words: String, color: Color, size: int = 10, center: bool = false) -> void:
	if center:
		x -= roundf(face.get_string_size(words,HORIZONTAL_ALIGNMENT_LEFT,-1,size).x/2)
	draw_string(face,Vector2(x,y+1),words,HORIZONTAL_ALIGNMENT_LEFT,-1,size,INK)
	draw_string(face,Vector2(x,y),words,HORIZONTAL_ALIGNMENT_LEFT,-1,size,color)

func _glow(p: Vector2, radius: float, color: Color, a: float) -> void:
	draw_texture_rect(halo,Rect2((p-Vector2.ONE*radius).round(),Vector2.ONE*radius*2),false,Color(color,a))

func _box(p: Vector2, x: int, y: int, w: int, h: int, c: Color) -> void:
	draw_rect(Rect2(p.round()+Vector2(x,y),Vector2(w,h)),c)

func _gate() -> void:
	var p := run.home
	var c := GOLD if run.loot else MUTED
	_glow(p-Vector2(0,12),34,c,0.4)
	_box(p,-12,-28,24,28,Color("142531"))
	_box(p,-8,-24,16,22,Color("080f1b"))
	for x in [-12,9]:
		_box(p,x,-26,3,26,Color("995739"))
		_box(p,x,-26,1,26,GOLD)
	_box(p,-16,-29,32,4,Color("754234"))
	_box(p,-17,-30,34,1,c)
	_box(p,-14,-2,28,2,c)
	if run.loot:
		_glow(p-Vector2(0,16),26,GOLD,0.65)
		for i in 3:
			var q := p - Vector2(0,8+i*5+roundi(sin(run.clock*5)))
			draw_polyline(PackedVector2Array([q+Vector2(-4,3),q,q+Vector2(4,3)]),GOLD,1)
	else:
		_write(p.x,p.y-9,"归",PALE,11,true)

func _lantern(i: int, selected: bool) -> void:
	var p := run.hooks[i]
	_box(p,0,-19,2,19,Color("856044"))
	_box(p,-4,-2,10,2,Color("9c7451"))
	p.y -= 18
	var lit := not run.spent[i] and p.y+8 < run.water
	var near := run.can_hook(i)
	var c := (AQUA if near else Color("55a9ac")) if lit else Color("3c4a4e")
	if lit:
		_glow(p,22+2*sin(run.clock*4+i),c,0.62 if near else 0.26)
	_box(p,-5,-5,11,10,INK)
	_box(p,-4,-4,9,8,c)
	_box(p,-3,-6,7,2,Color("af8661"))
	_box(p,-3,4,7,2,Color("af8661"))
	if lit:
		_box(p,-1,-3,3,6,PALE if near else MUTED)
		_box(p,0,6,1,3,c)
	if selected and lit:
		for side in [-1,1]:
			_box(p,side*8,-4,1,8,c)
			_box(p,side*7,-5,1,1,c)
			_box(p,side*7,4,1,1,c)

func _flame(p: Vector2, c: Color) -> void:
	_glow(p,26,c,0.68)
	_box(p,-5,-1,11,5,c)
	_box(p,-4,-4,9,9,c)
	_box(p,-2,-7,5,13,c)
	_box(p,0,-10,2,4,c)
	_box(p,-2,-1,5,5,Color("fff8bf"))
	_box(p,0,-4,2,5,Color.WHITE)
	for k in 4:
		var offset := fposmod(run.clock*9 + k*4.5,18.0)
		_box(p,roundi(sin(k*2.7+offset*0.21)*6),-roundi(offset)-4,1,1,c)

func _player() -> void:
	var p := run.pos.round()
	var frame := int(run.clock*2.5)%2
	if not run.grounded:
		frame = 8 if run.target >= 0 else (7 if run.velocity.y < 0 else 9)
	elif absf(run.velocity.x) > 0.1:
		frame = [2,3,4,3][int(run.clock*10)%4]
	for i in trail.size():
		_glow(trail[i]-Vector2(0,10),14,AQUA,0.37-0.035*i)
	_glow(p-Vector2(0,11),29,GOLD,0.36)
	draw_set_transform(p,0,Vector2(run.facing,1))
	for offset in [Vector2.LEFT,Vector2.RIGHT,Vector2.DOWN,Vector2.UP]:
		draw_texture(frames[frame],Vector2(-8,-24)+offset,Color(0.06,0.08,0.16,0.88))
	draw_texture(frames[frame],Vector2(-8,-24))
	draw_set_transform(Vector2.ZERO,0,Vector2.ONE)
	for i in run.loot:
		var q := p + Vector2(-run.facing * (11+i*6),-15+roundi(sin(run.clock*5+i)*2))
		_glow(q,9,GOLD,0.8)
		_box(q,-1,-2,3,5,GOLD)
		_box(q,0,-1,1,3,PALE)

func _ghost() -> void:
	if not run.loot or run.sleeping > 0.8:
		return
	var p := run.shade.round()
	_glow(p,30,RED,0.65)
	if run.sleeping > 0:
		draw_arc(p,9+run.sleeping*15,0,TAU,20,RED)
		return
	for i in 6:
		_box(p,-9+i*3,1,3,6+roundi(3*sin(run.clock*9+i*2)),Color("963848"))
	_box(p,-9,-3,18,8,Color("bf4451"))
	_box(p,-7,-7,14,8,RED)
	_box(p,-5,-9,10,3,RED)
	_box(p,-7,-4,14,8,Color("280f27"))
	for x in [-5,2]:
		_box(p,x,-2,3,3,Color("ffbc89"))

func _draw() -> void:
	var t := run.clock
	paint_back(run.slabs,t,run.loot/3.0,run.level)
	_weather()
	_gate()
	var aim := _aim() if run.target < 0 else -1
	if run.can_hook(aim):
		var from := run.pos - Vector2(0,13)
		var to := run.hooks[aim] - Vector2(0,18)
		for i in range(1,14):
			var u := (i + fposmod(t*3,1))/14.0
			_box(from.lerp(to,u),0,0,1,1,Color(AQUA,0.65))
	for i in run.hooks.size():
		_lantern(i,i == aim)
	for i in run.wicks.size():
		if run.found[i]:
			continue
		var w := run.wicks[i]
		_box(w,-6,-3,13,3,Color("805038"))
		_box(w,-5,-4,11,1,GOLD)
		if w.y-10 < run.water:
			_flame(w-Vector2(0,12+roundi(2*sin(t*4+i))),GOLD)
	_player()
	paint_water(run.water,t)
	if run.frost > 0:
		_box(Vector2(0,run.water),0,-1,480,3,ICE)
		_box(Vector2(0,run.water),0,2,480,6,Color(ICE,0.35))
	_ghost()
	if run.frost > 0 and run.sleeping <= 0.8:
		draw_rect(Rect2(run.shade.round()-Vector2(11,12),Vector2(22,25)),Color(ICE,0.42))
		draw_rect(Rect2(run.shade.round()-Vector2(11,12),Vector2(22,25)),ICE,false,1)
	for fx in flashes:
		var u: float = fx.age / 0.45
		for i in 16:
			var q: Vector2 = fx.origin + Vector2.RIGHT.rotated(i*TAU/16)*sqrt(u)*(14+i%3*5) + Vector2(0,u*u*8)
			_box(q,0,0,2,2,Color(fx.color,1-u))
	if hit_flash > 0:
		draw_rect(Rect2(0,0,480,270),Color(RED,hit_flash))
	_hud()

func _weather() -> void:
	if run.wind != 0:
		var side := signf(run.wind)
		for i in 10:
			var x := fposmod(71*i + run.clock*(77+i*8),480)
			var y := 41+(i*51)%176+sin(run.clock*3+i)*4
			var p := Vector2(x if side > 0 else 480-x,y).round()
			_box(p,0,0,9+i%5,1,Color(ICE,0.27))
			_box(p,9 if side>0 else 0,0,3,1,Color(PALE,0.48))
	if run.seal == Vector2.ZERO or run.seal_used:
		return
	var mark := run.seal + Vector2(0,-13+roundi(sin(run.clock*4)))
	var c := ICE if run.loot > 0 else Color("7098b4")
	_glow(mark,24,c,0.7)
	_box(run.seal,-10,-2,21,2,c)
	for n in 6:
		var offset := Vector2.UP.rotated(TAU*n/6)
		draw_line(mark,(mark+offset*9).round(),c,1)
		for side in [-1,1]:
			draw_line((mark+offset*5).round(),(mark+offset*5+offset.rotated(side)*4).round(),c,1)
	_box(mark,-1,-1,3,3,Color.WHITE)

func _hud() -> void:
	var i := run.level
	_box(Vector2.ZERO,0,0,480,24,INK)
	_box(Vector2.ZERO,0,23,480,1,Color("36555b"))
	_write(9,16,"井 灯",GOLD,13)
	_write(52,16,"%02d / %02d    %s" % [i+1,well_count,Dive.ROOMS[i].name],PALE,11)
	_write(153,16,"灯芯",MUTED)
	_diamonds(183,12,run.loot)
	if run.frost > 0:
		_write(229,16,"冰封  %.1f 秒" % run.frost,ICE,11)
	elif run.loot:
		_write(229,16,"涨潮  %.1f 秒" % run.elapsed,RED,11)
	else:
		_write(229,16,"取芯才会涨水",AQUA)
	if run.wind != 0:
		_write(307,16,"风向 →" if run.wind > 0 else "← 风向",ICE,11)
	_write(363,16,"最佳 %d/3" % best[i],MUTED)
	_write(426,16,"Esc 选关",MUTED)
	_box(Vector2.ZERO,0,249,480,21,INK)
	_box(Vector2.ZERO,0,249,480,1,Color("345059"))
	if paused or run.state != "play":
		_panel()
		return
	var action := ""
	if run.at_home() and run.loot:
		action = "E  带回 %d 枚灯芯" % run.loot
	elif run.near_wick() >= 0:
		action = "E  取灯芯   ·   水涨得更快" if run.loot else "E  取灯芯   ·   唤醒潮水"
	elif run.note_time > 0:
		action = run.note
	if not action.is_empty():
		_write(240,264,action,GOLD,11,true)
	elif run.loot:
		_write(240,264,"回到%s井口按 E 撤离    ·    借灯飞跃能撞散水鬼" % ("左上" if run.home.x < 200 else "右上"),PALE,11,true)
	else:
		_write(240,264,"A D 移动    空格 跳    S 下落    E 取芯 / 回井    F 或点击青灯飞跃 · 每盏一次",PALE,11,true)

func _diamonds(x: int,y: int,n: int) -> void:
	for j in 3:
		var p := Vector2(x+j*12,y)
		var c := GOLD if n > j else Color("47606b")
		draw_colored_polygon(PackedVector2Array([p+Vector2(0,-5),p+Vector2(4,0),p+Vector2(0,5),p+Vector2(-4,0)]),c)
		if n > j:
			_box(p,-1,-2,1,3,PALE)

func _frame(rect: Rect2, c: Color) -> void:
	draw_rect(rect,INK)
	draw_rect(rect.grow(-3),Color(c,0.28),false,1)
	draw_rect(rect,Color(c,0.7),false,1)
	for x in [rect.position.x,rect.end.x-1]:
		for y in [rect.position.y,rect.end.y-1]:
			_box(Vector2(x,y),-2,-2,5,5,c)

func _status() -> String:
	if not best.has(0):
		return "已通关   ·   十八芯齐明" if best.min()==3 else "已通关   ·   六井归灯"
	if _first_clear():
		return "上篇已通关   ·   九芯齐明" if best[0]+best[1]+best[2] == 9 else "上篇已通关"
	return "已过 %d / %d 关" % [well_count-best.count(0),well_count]

func _select_panel() -> void:
	_frame(Rect2(42,24,396,222),AQUA)
	_write(61,49,"选 关",PALE,15)
	_write(240,48,_status(),GOLD,12,true)
	_write(367,48,"%02d / 18 芯" % best.reduce(func(a,b): return a+b,0),MUTED)
	for i in well_count:
		var x := 61+(i%3)*122
		var y := 61+floori(i/3.0)*60
		var c := AQUA if i == run.level else Color("47606b")
		draw_rect(Rect2(x,y,114,53),Color("122635"))
		draw_rect(Rect2(x,y,114,53),c,false,1)
		_write(x+8,y+18,"%d    %s" % [i+1,Dive.ROOMS[i].name],PALE,12)
		_write(x+76,y+18,"已过关" if best[i] else "未过关",GOLD if best[i] else MUTED,10)
		_diamonds(x+13,y+36,best[i])
		_write(x+58,y+40,"%.2f 秒" % fastest[i] if best[i] else "—",MUTED,10)
	_write(240,197,"按 1 至 6 开始对应关卡    ·    每井带回一枚即可过关",PALE,11,true)
	_write(240,220,"Esc 返回      R 重试本井      F11 全屏      M %s" % ("开声音" if muted else "静音"),AQUA,11,true)

func _finale() -> void:
	var full := finish == "all"
	var n := well_count if full else 3
	var total := 0
	for j in n:
		total += best[j]
	_frame(Rect2(47,26,386,218),GOLD)
	for j in 38:
		var p := Vector2(53+(j*71)%372,232-fposmod(playing_time*(6+j%7)+j*51,196))
		_box(p,0,0,1,1,Color(GOLD,0.3+0.23*sin(playing_time*3+j)))
	_glow(Vector2(240,69),92,GOLD,0.14)
	_write(240,49,"井  灯     ·     潮  回",GOLD,11,true)
	_write(240,79,"恭喜通关" if full else "上篇已通关",PALE,23,true)
	var title := "六井归灯" if full else "三井归灯"
	if total == n*3:
		title = "十八芯齐明   ·   全收集" if full else "九芯齐明   ·   上篇全收集"
	_write(240,100,"%s     %d / %d" % [title,total,n*3],GOLD,12,true)
	for j in n:
		var x := 240+int((j-(n-1)/2.0)*58)
		var p := Vector2(x,130+sin(playing_time*2+j)*1.5)
		_glow(p,22,GOLD,0.7)
		_box(p,-8,-7,17,15,Color("c36132"))
		_box(p,-6,-8,13,17,GOLD)
		_box(p,-2,-8,5,17,PALE)
		for edge in [-11,8]:
			_box(p,-6,edge,13,3,Color("a06a40"))
		_box(p,0,11,1,5,GOLD)
		_write(x,162,Dive.ROOMS[j].name,PALE,11,true)
		_diamonds(x-12,173,best[j])
	_write(240,199,"%s   带回 %d 枚   ·   %.2f 秒" % [Dive.ROOMS[run.level].name,run.loot,run.elapsed],MUTED,11,true)
	_write(240,225,"E 选关     R 重试本井" if full else "E 进入下篇     Esc 选关     R 重试本井",AQUA,12,true)

func _panel() -> void:
	draw_rect(Rect2(0,0,480,270),Color(INK,0.74))
	if save_failed:
		_write(240,263,"成绩保存失败，请检查存档目录是否可写",RED,10,true)
	if paused:
		_select_panel()
		return
	if finish != "":
		_finale()
		return
	var won := run.state == "safe"
	var c := GOLD if won else RED
	_frame(Rect2(71,58,338,154),c)
	_write(240,87,("%s  ·  已通关" % Dive.ROOMS[run.level].name) if won else "潮水吞没了灯火",c,17,true)
	if won:
		_write(240,115,"带回 %d 枚    ·    %.2f 秒" % [run.loot,run.elapsed],PALE,13,true)
		var record := "新纪录    " if new_record else ""
		_write(240,138,record+"本井最佳 %d 枚    %.2f 秒" % [best[run.level],fastest[run.level]],MUTED,11,true)
		_write(240,160,_status(),GOLD,11,true)
		_write(240,190,"E 进入%s      R 重试本井      Esc 选关" % Dive.ROOMS[_next_well()].name,AQUA,11,true)
	else:
		_write(240,124,"未送回的灯芯留在井底",PALE,12,true)
		_write(240,150,"给回程留一盏青灯，或借飞跃撞散水鬼。",MUTED,11,true)
		_write(240,186,"E 再试一次      Esc 选关",AQUA,12,true)
