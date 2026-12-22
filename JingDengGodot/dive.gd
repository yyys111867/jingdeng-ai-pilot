extends RefCounted

# Feet and platform tops share the same 480 x 270 pixel coordinate system.
const ROOMS = [
	{
		"name":"苔井", "home":38, "speed":6.0,
		"rows":[[15,62,110],[169,62,92],[347,62,116],
			[77,102,116],[233,102,94],[376,102,73],
			[16,142,80],[151,142,114],[314,142,117],
			[63,182,119],[228,182,109],[379,182,84],
			[14,222,452]],
		"hooks":[[91,62],[273,102],[418,62],[191,142],[102,182],[324,142]],
		"wicks":[[167,102],[392,142],[221,222]]
	},
	{
		"name":"悬桥", "home":442, "speed":7.0,
		"rows":[[344,62,121],[163,62,116],[16,62,84],
			[240,102,91],[76,102,90],[391,102,70],
			[20,142,72],[139,142,76],[291,142,89],
			[64,182,80],[178,182,108],[336,182,125],
			[16,222,448]],
		"hooks":[[369,62],[197,62],[101,102],[307,142],[419,182],[184,182]],
		"wicks":[[49,62],[371,182],[70,222]]
	},
	{
		"name":"沉钟", "home":38, "speed":8.0,
		"rows":[[14,62,93],[211,62,70],[370,62,94],
			[107,102,68],[290,102,53],[404,102,52],
			[23,142,74],[183,142,55],[336,142,70],
			[91,182,78],[234,182,54],[414,182,52],
			[16,222,448]],
		"hooks":[[82,62],[252,62],[140,102],[375,142],[263,182],[436,182]],
		"wicks":[[427,62],[59,142],[354,222]]
	},
	{
		"name":"霜泉", "home":38, "speed":7.0, "seal":[301,222],
		"rows":[[14,62,111],[200,62,81],[387,62,76],
			[106,102,96],[279,102,74],[378,102,86],
			[33,142,78],[152,142,104],[315,142,119],
			[67,182,90],[206,182,89],[368,182,92],
			[16,222,448]],
		"hooks":[[93,62],[301,102],[444,102],[213,142],[240,182],[337,142]],
		"wicks":[[177,142],[414,102],[277,222]]
	},
	{
		"name":"风窟", "home":442, "speed":7.5, "wind":30.0,
		"rows":[[13,62,86],[173,62,79],[365,62,100],
			[39,102,91],[222,102,102],[326,102,94],
			[50,142,74],[143,142,97],[284,142,98],[407,142,57],
			[17,182,111],[155,182,73],[250,182,68],[382,182,83],
			[16,222,448]],
		"hooks":[[381,62],[234,102],[101,102],[377,142],[196,182],[313,142]],
		"wicks":[[345,142],[63,102],[156,222]]
	},
	{
		"name":"月蚀", "home":47, "speed":8.0, "seal":[338,222], "wind":34.0,
		"rows":[[15,62,115],[247,62,91],[391,62,73],
			[97,106,105],[278,96,90],[398,96,65],
			[27,149,57],[147,148,76],[296,139,77],[407,151,57],
			[64,188,82],[229,179,79],[338,190,126],
			[16,222,448]],
		"hooks":[[95,62],[285,96],[459,96],[164,148],[263,179],[365,139]],
		"wicks":[[199,148],[429,96],[308,222]]
	}
]
const REACH = 158.0
const JUMP = 302.0
const GRAVITY = 920.0
const FREEZE_DURATION = 4.0
const SEAL_RADIUS = 13.0
const WIND_PHASE = 2.6
var slabs: Array[Rect2] = []
var hooks: Array[Vector2] = []
var wicks: Array[Vector2] = []
var spent: Array[bool] = []
var found: Array[bool] = []
var level := 0
var home: Vector2
var pos: Vector2
var velocity := Vector2.ZERO
var facing := 1
var grounded := true
var grace := 0.0
var buffered := 0.0
var skip_y := -100.0
var state := "play"
var water := 245.0
var clock := 0.0
var elapsed := 0.0
var loot := 0
var target := -1
var source: Vector2
var flight := 0.0
var shade: Vector2
var sleeping := 0.0
var invuln := 0.0
var seal := Vector2.ZERO
var seal_used := false
var frost := 0.0
var wind := 0.0
var wind_speed := 0.0
var note := ""
var note_time := 0.0
var effects: Array[String] = []

func _init(index: int = 0) -> void:
	level = index
	var data: Dictionary = ROOMS[index]
	for rect in data.rows:
		slabs.append(Rect2(rect[0],rect[1],rect[2],9))
	for h in data.hooks:
		hooks.append(Vector2(h[0],h[1]))
		spent.append(false)
	for w in data.wicks:
		wicks.append(Vector2(w[0],w[1]))
		found.append(false)
	if data.has("seal"):
		seal = Vector2(data.seal[0], data.seal[1])
	wind_speed = float(data.get("wind", 0.0))
	wind = wind_speed
	home = Vector2(data.home,62)
	facing = 1 if home.x < 200 else -1
	pos = home + Vector2(30 * facing,0)
	shade = Vector2(240,220)

func hint(line: String, duration: float = 1.6) -> void:
	note = line
	note_time = duration

func near_wick() -> int:
	for i in wicks.size():
		if not found[i] and pos.distance_to(wicks[i]) <= 20 and water > wicks[i].y - 10:
			return i
	return -1

func at_home() -> bool:
	return pos.distance_to(home) < 24.0

func use() -> void:
	if state != "play" or target >= 0:
		return
	if at_home() and loot > 0:
		state = "safe"
		effects.append("home")
		return
	var i := near_wick()
	if i < 0:
		hint("靠近金色灯芯按 E 取走" if loot == 0 else "回到井口按 E，或继续找灯芯")
		return
	if loot == 0:
		shade = Vector2(430 if pos.x < 240 else 50,194)
		sleeping = 1.8
	found[i] = true
	loot += 1
	effects.append("wick")
	hint(["","水醒了！带回井口，或再拿一枚","潮水加快了，借灯能撞散水鬼","三芯齐了，快回井口！"][loot],2.2)

func can_hook(i: int) -> bool:
	if i < 0 or i >= hooks.size() or spent[i] or hooks[i].y - 10 >= water:
		return false
	var d := pos.distance_to(hooks[i])
	return d >= 17.0 and d <= REACH

func aim(direction: Vector2) -> int:
	var pick := -1
	var best := -INF
	for i in hooks.size():
		if not can_hook(i):
			continue
		var diff := hooks[i] - pos
		var score := diff.normalized().dot(direction.normalized()) * 120.0 - diff.length() * 0.25
		if direction.is_zero_approx():
			score = -hooks[i].distance_to(home if loot > 0 else wicks[0])
		if score > best:
			best = score
			pick = i
	return pick

func hook(i: int) -> void:
	if state != "play" or target != -1:
		return
	if not can_hook(i):
		hint("向亮着的青灯靠近一点",0.9)
		return
	target = i
	source = pos
	flight = 0
	spent[i] = true
	velocity = Vector2.ZERO
	facing = 1 if hooks[i].x > pos.x else -1
	grounded = false
	grace = 0
	buffered = 0
	skip_y = -100
	effects.append("fly")

func drop() -> void:
	if grounded and target < 0 and pos.y < 220 and state == "play":
		skip_y = pos.y
		grounded = false
		grace = 0
		buffered = 0
		velocity.y = 85

func walk(dt: float, axis: float, held: bool) -> void:
	if axis != 0:
		facing = 1 if axis > 0 else -1
	velocity.x = move_toward(velocity.x, axis * 145.0, (1580.0 if grounded else 1040.0) * dt)
	grace = 0.095 if grounded else maxf(0,grace-dt)
	if buffered > 0 and grace > 0:
		velocity.y = -JUMP
		buffered = 0
		grace = 0
		grounded = false
		effects.append("jump")
	buffered = maxf(0,buffered-dt)
	if not held and velocity.y < -150:
		velocity.y = -150
	velocity.y = minf(365,velocity.y + GRAVITY * dt)
	var drift := 0.0 if grounded else wind
	pos.x = clampf(pos.x + (velocity.x + drift)*dt,19,461)
	var before := pos.y
	pos.y += velocity.y*dt
	if pos.y < 41:
		pos.y = 41
		velocity.y = maxf(velocity.y,0)
	grounded = false
	if velocity.y >= 0:
		for slab in slabs:
			var y := slab.position.y
			if y == skip_y or before > y+0.01 or pos.y < y:
				continue
			if pos.x >= slab.position.x-4 and pos.x <= slab.end.x+4:
				pos.y = y
				velocity.y = 0
				grounded = true
				break
	if pos.y > skip_y + 2:
		skip_y = -100

func tick(dt: float, axis: float, held: bool) -> void:
	if state != "play":
		return
	clock += dt
	wind = wind_speed if fposmod(clock, WIND_PHASE * 2.0) < WIND_PHASE else -wind_speed
	note_time = maxf(0,note_time-dt)
	var rushing := target >= 0
	if rushing:
		flight = minf(1,flight + dt / 0.21)
		pos = source.lerp(hooks[target],1-pow(1-flight,2)) - Vector2(0,12*sin(PI*flight))
		pos.y = maxf(41,pos.y)
		if flight >= 1:
			pos = hooks[target]
			target = -1
			grounded = true
			invuln = 0.22
			effects.append("land")
	else:
		walk(dt,axis,held)
	if loot == 0:
		return
	elapsed += dt
	invuln = maxf(0,invuln-dt)
	if not seal_used and seal != Vector2.ZERO and water > seal.y - 10.0 and pos.distance_to(seal) <= SEAL_RADIUS:
		seal_used = true
		frost = FREEZE_DURATION
		effects.append("freeze")
		hint("冰印冻结了潮水和水鬼", 2.0)
		return
	var hazard_time := dt
	if frost > 0.0:
		hazard_time -= minf(frost, dt)
		frost = maxf(0.0, frost - dt)
	if hazard_time > 0.0:
		_advance_hazards(hazard_time, rushing)
	if water <= pos.y - 10.0:
		state = "lost"
		effects.append("lost")

func _advance_hazards(dt: float, rushing: bool) -> void:
	water -= dt * (float(ROOMS[level].speed) + 3.6 * (loot-1))
	sleeping = maxf(0,sleeping-dt)
	if sleeping <= 0:
		var chase := pos - Vector2(0,10)
		shade = shade.move_toward(chase,dt * (34 + 6*level + 8*loot))
		if shade.distance_to(chase) < (26 if rushing else 13):
			if rushing or invuln > 0:
				effects.append("break")
				sleeping = 3.5
				hint("撞散水鬼了",0.9)
			else:
				water -= 23
				sleeping = 2.0
				effects.append("hit")
				hint("水鬼追上来了，水位猛涨！")
			shade = Vector2(451 if pos.x < 240 else 29,clampf(water-14,60,215))
