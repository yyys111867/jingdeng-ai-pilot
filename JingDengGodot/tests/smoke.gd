extends SceneTree

const Dive := preload("res://dive.gd")
const DT := 1.0 / 60.0

var failures := 0


func _initialize() -> void:
	for index in Dive.ROOMS.size():
		_test_dive(index)
	_test_hook_range_and_spent()
	_test_water_and_failure()
	_test_rush_breaks_shade()
	_test_frost(3)
	_test_frost(5)
	_test_wind(4)
	_test_wind(5)
	if failures == 0:
		print("PASS: all six wells, wick settlement, hooks, water, shade, frost and wind")
		quit(0)
	else:
		printerr("FAIL: %d smoke assertions failed" % failures)
		quit(1)


func _test_dive(index: int) -> void:
	var dive := Dive.new(index)
	var label: String = Dive.ROOMS[index]["name"]
	_check(dive.loot == 0 and dive.state == "play", label + ": fresh dive")
	_check(dive.wicks.size() == 3 and dive.hooks.size() == 6, label + ": map content")
	if index >= 3:
		for i in dive.hooks.size():
			for wick in dive.wicks:
				_check(absf(wick.x - dive.hooks[i].x) >= 22.0, label + ": lamp and wick have space to walk between")
				if dive.can_hook(i):
					_check(dive.hooks[i].distance_to(wick) > 20.0, label + ": cannot hook straight to a wick from spawn")
	if not _pick_up_accessible_wick(dive):
		_check(false, label + ": reach a wick from the spawn with walk/drop/use")
		return
	_check(dive.loot == 1 and dive.found.count(true) == 1, label + ": one wick acquired")
	_check(dive.effects.has("wick"), label + ": wick event")
	_check(dive.water < 245.0, label + ": tide starts after pickup")
	if not _return_via_upper_lamp(dive):
		_check(false, label + ": return to the well with hook/walk/use")
		return
	_check(dive.state == "safe" and dive.loot == 1, label + ": successful settlement")
	_check(dive.effects.has("home"), label + ": home event")
	print("PASS: %s retrieved a wick and returned" % label)


func _pick_up_accessible_wick(dive: Dive) -> bool:
	var wick_index := 1 if dive.level == 1 or dive.level == 2 else 0
	for frame in 180:
		if dive.near_wick() == wick_index:
			dive.use()
			dive.tick(DT, 0.0, false)
			return dive.loot == 1
		var delta := dive.wicks[wick_index].x - dive.pos.x
		var safe_to_drop := dive.level < 3 or absf(delta) <= 24.0
		if dive.level > 0 and dive.grounded and dive.pos.y < dive.wicks[wick_index].y and safe_to_drop:
			dive.drop()
		var axis := signf(delta) if absf(delta) > 5.0 else 0.0
		dive.tick(DT, axis, false)
	return false


func _return_via_upper_lamp(dive: Dive) -> bool:
	if not dive.can_hook(0):
		return false
	dive.hook(0)
	for frame in 120:
		if dive.state != "play":
			return false
		if dive.target < 0 and dive.at_home():
			dive.use()
			return dive.state == "safe"
		dive.tick(DT, signf(dive.home.x - dive.pos.x), false)
	return false


func _test_hook_range_and_spent() -> void:
	var dive := Dive.new(0)
	_check(not dive.can_hook(2), "distant lamp starts out of range")
	dive.hook(2)
	_check(dive.target == -1 and not dive.spent[2], "out-of-range hook leaves lamp unused")
	_check(dive.can_hook(0), "nearby lamp is in range")
	dive.hook(0)
	_check(dive.target == 0 and dive.spent[0] and dive.effects.has("fly"), "hook spends the lamp on launch")
	_advance(dive, 14, 0.0)
	_check(dive.target == -1 and dive.effects.has("land"), "hook finishes at the lamp")
	_advance(dive, 21, -1.0)
	var distance := dive.pos.distance_to(dive.hooks[0])
	_check(distance >= 17.0 and distance <= Dive.REACH, "spent-lamp retry is in normal range")
	_check(not dive.can_hook(0), "spent lamp cannot be reused from in range")
	dive.hook(0)
	_check(dive.target == -1 and dive.effects.count("fly") == 1, "retry launches no second rush")


func _test_water_and_failure() -> void:
	var dive := Dive.new(2)
	_advance(dive, 600, 0.0)
	_check(dive.state == "play" and dive.water == 245.0 and dive.elapsed == 0.0, "tide waits until first pickup")
	if not _pick_up_accessible_wick(dive):
		_check(false, "flood test: acquire the reachable wick")
		return
	var initial_water := dive.water
	_advance(dive, 60, 0.0)
	_check(dive.water < initial_water, "tide rises while the wick is carried")
	_advance(dive, 1800, 0.0)
	_check(dive.state == "lost" and dive.effects.has("lost"), "rising water ends the dive")


func _test_rush_breaks_shade() -> void:
	var dive := Dive.new(0)
	if not _pick_up_accessible_wick(dive) or not dive.can_hook(0):
		_check(false, "shade test: reach the wick with a lamp in range")
		return
	# Isolate a collision by placing the awake shade on the start of the rush.
	dive.shade = dive.pos - Vector2(0, 10)
	dive.sleeping = 0.0
	dive.hook(0)
	dive.tick(DT, 0.0, false)
	_check(dive.effects.has("break") and not dive.effects.has("hit"), "rushing through the shade disperses it")
	_check(dive.sleeping > 3.0, "dispersed shade enters its cooldown")


func _test_frost(index: int) -> void:
	var dive := Dive.new(index)
	dive.pos = dive.seal
	dive.tick(DT, 0.0, false)
	_check(not dive.seal_used and dive.frost == 0.0, "ice seal stays available until after a wick is collected")
	dive.pos = dive.wicks[2]
	dive.use()
	_check(dive.loot == 1, "frost fixture: bottom wick collected")
	dive.pos = dive.seal
	dive.shade = dive.pos - Vector2(0, 10)
	dive.sleeping = 0.4
	dive.tick(DT, 0.0, false)
	_check(dive.seal_used and is_equal_approx(dive.frost, 4.0), "ice seal grants four seconds on contact")
	_check(dive.effects.count("freeze") == 1, "ice seal emits one freeze event")
	var water_before := dive.water
	var shade_before := dive.shade
	_advance(dive, 180, 0.0)
	_check(is_equal_approx(dive.frost, 1.0), "frost ticks down independently")
	_check(dive.water == water_before and dive.shade == shade_before and dive.sleeping == 0.4, "frost pauses both hazards")
	dive.pos.x -= 40
	dive.tick(dive.frost, 0.0, false)
	_check(dive.frost == 0.0 and dive.water == water_before and dive.shade == shade_before, "neither hazard advances during the four frozen seconds")
	_advance(dive, 36, 0.0)
	_check(dive.water < water_before and dive.shade != shade_before, "water and shade resume after thawing")
	dive.pos = dive.seal
	dive.tick(DT, 0.0, false)
	_check(dive.frost == 0.0 and dive.effects.count("freeze") == 1, "ice seal cannot be used twice")


func _test_wind(index: int) -> void:
	var windy := Dive.new(index)
	var control := Dive.new(index)
	control.wind_speed = 0.0
	_advance(windy, 12, 0.0)
	_advance(control, 12, 0.0)
	_check(windy.grounded and windy.pos == control.pos and windy.wind > 0.0, "wind has no drift on solid footing")
	windy.drop()
	control.drop()
	_advance(windy, 10, 0.0)
	_advance(control, 10, 0.0)
	_check(not windy.grounded and windy.pos.x > control.pos.x and windy.pos.y == control.pos.y, "airborne character drifts horizontally in the wind")
	_advance(windy, 157, 0.0)
	_check(windy.wind < 0.0, "wind reverses direction after its first phase")
	_advance(windy, 155, 0.0)
	_check(windy.wind > 0.0, "wind returns to its first direction periodically")

	windy = Dive.new(index)
	control = Dive.new(index)
	control.wind_speed = 0.0
	windy.hook(0)
	control.hook(0)
	_advance(windy, 6, 0.0)
	_advance(control, 6, 0.0)
	_check(windy.target == 0 and windy.pos == control.pos, "airborne hook flight follows the same path with or without wind")


func _advance(dive: Dive, frames: int, axis: float) -> void:
	for frame in frames:
		dive.tick(DT, axis, false)


func _check(condition: bool, detail: String) -> void:
	if not condition:
		failures += 1
		printerr("FAIL: " + detail)
