extends SceneTree

const Dive = preload("res://dive.gd")
const DT := 1.0/60
var r: Dive
var failures := 0

# The routes use the same movement, jumping, dropping and hook calls as the player.
func go(x: float, y: float, jump := false, fall := false) -> void:
	if jump:
		r.buffered = 0.125
	for k in 175:
		if fall and r.grounded and r.pos.y < y:
			r.drop()
		var dx := x-r.pos.x
		var axis := signf(dx) if absf(dx)>6 else 0.0
		r.tick(DT,axis,jump)
		if r.grounded and absf(r.pos.x-x) <= 6 and is_equal_approx(y,r.pos.y):
			return
		if r.state != "play":
			break
	fail("missed ledge %s" % Vector2(x,y))

func fail(why: String) -> void:
	printerr("well %d at %s, %s" % [r.level+1,r.pos,why])
	failures += 1

func fly(i: int) -> void:
	if not r.can_hook(i):
		fail("cannot use lamp %d" % i)
		return
	r.hook(i)
	for k in 14:
		r.tick(DT,0,false)

func take() -> void:
	var before := r.loot
	r.use()
	if r.loot != before+1:
		fail("missed wick")

func home(count: int) -> void:
	go(r.home.x,62)
	r.use()
	if r.state != "safe" or r.loot != count:
		fail("failed to return")
	else:
		print("well ",r.level+1," hauled ",r.loot," using ",r.spent.count(true)," lamps in %.2fs" % r.elapsed)

func unassisted_home() -> void:
	if r.spent.has(true):
		fail("the no-lamp route used a lamp")
	home(1)

func _initialize() -> void:
	r = Dive.new(0)
	go(221,222,false,true)
	take()
	fly(5)
	go(392,142)
	take()
	fly(1)
	go(167,62,true)
	go(167,102,false,true)
	take()
	fly(0)
	home(3)

	r = Dive.new(3)
	go(277,222,false,true)
	take()
	go(301,222)
	fly(5)
	fly(2)
	go(414,102)
	take()
	fly(1)
	fly(3)
	go(177,142)
	take()
	fly(0)
	home(3)

	r = Dive.new(4)
	go(156,222,false,true)
	take()
	fly(2)
	go(63,102)
	take()
	go(90,102)
	fly(1)
	fly(3)
	go(345,142)
	take()
	fly(0)
	home(3)

	r = Dive.new(5)
	go(308,222,false,true)
	take()
	go(338,222)
	fly(5)
	fly(2)
	go(429,96)
	take()
	go(415,96)
	fly(1)
	fly(3)
	go(199,148)
	take()
	fly(0)
	home(3)

	r = Dive.new(1)
	go(70,222,false,true)
	take()
	fly(2)
	go(49,62,true)
	take()
	fly(1)
	fly(3)
	go(365,142)
	go(371,182,false,true)
	take()
	fly(0)
	home(3)

	r = Dive.new(2)
	go(354,222,false,true)
	take()
	fly(3)
	go(422,102,true)
	go(427,62,true)
	take()
	go(354,142,false,true)
	fly(1)
	fly(2)
	go(108,102)
	go(59,142,false,true)
	take()
	fly(0)
	home(3)

	r = Dive.new(0)
	go(167,102)
	take()
	go(113,62,true)
	unassisted_home()
	r = Dive.new(1)
	go(371,182,false,true)
	take()
	go(357,142,true)
	go(408,102,true)
	go(436,62,true)
	unassisted_home()
	r = Dive.new(2)
	go(59,142,false,true)
	take()
	go(115,102,true)
	go(75,62,true)
	unassisted_home()

	r = Dive.new(3)
	go(174,102)
	go(177,142,false,true)
	take()
	go(158,102,true)
	go(116,62,true)
	unassisted_home()

	r = Dive.new(4)
	go(345,142,false,true)
	take()
	go(356,102,true)
	go(390,62,true)
	unassisted_home()

	r = Dive.new(5)
	go(181,106)
	go(199,148,false,true)
	take()
	go(156,106,true)
	go(114,62,true)
	unassisted_home()
	quit(1 if failures else 0)
