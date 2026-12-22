extends SceneTree

var game

func _initialize() -> void:
	if not "--demo-test" in OS.get_cmdline_user_args():
		quit(2)
		return
	call_deferred("demo")

func shot(file: String) -> void:
	game.queue_redraw()
	await RenderingServer.frame_post_draw
	var frame := root.get_texture().get_image()
	var out := ProjectSettings.globalize_path("res://../tools/screenshots/six-" + file + ".png")
	if frame.save_png(out) != OK:
		quit(2)
	print(file," ",frame.get_size())

func send(k: int) -> void:
	var key := InputEventKey.new()
	key.keycode = k
	key.pressed = true
	game._input(key)

func demo() -> void:
	game = load("res://well.tscn").instantiate()
	root.add_child(game)
	game.set_physics_process(false)
	await process_frame
	game._physics_process(1.0/60)
	await shot("start")
	var motion := InputEventMouseMotion.new()
	motion.position = game.run.hooks[0] - Vector2(0,18)
	motion.relative = Vector2(7,0)
	game._input(motion)
	var pick: int = game._aim()
	send(KEY_F)
	var controls_ok: bool = pick == 0 and game.run.target == pick
	send(KEY_R)
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.pressed = true
	click.position = game.run.hooks[3] - Vector2(0,18)
	game._input(click)
	controls_ok = controls_ok and game.run.target == 3
	send(KEY_R)
	send(KEY_D)
	send(KEY_ESCAPE)
	await shot("pause")
	game._physics_process(1.0/60.0)
	controls_ok = controls_ok and game.run.clock == 0.0
	send(KEY_ESCAPE)
	var r = game.run
	for j in 40:
		r.tick(1.0/60,1,false)
	send(KEY_E)
	game._physics_process(1.0/60)
	print("collect ",r.pos," ",r.loot)
	for j in 172:
		r.tick(1.0/60,0,false)
	await shot("danger")
	send(KEY_F)
	for j in 6:
		game._physics_process(1.0/60)
	await shot("hook")
	for j in 11:
		game._physics_process(1.0/60)
	for j in 21:
		r.tick(1.0/60,-1,false)
	send(KEY_E)
	controls_ok = controls_ok and game.best[0] == 1
	await shot("exit")
	print("return ",r.pos," ",r.state)
	var win: bool = r.state == "safe"
	send(KEY_E)
	controls_ok = controls_ok and game.run.level == 1 and game.best[0] == 1
	await shot("second")
	send(KEY_ESCAPE)
	send(KEY_3)
	await shot("third")
	controls_ok = controls_ok and game.run.level == 2 and not game.paused
	game.best[0] = 3
	game.best[1] = 3
	game.fastest[1] = 7.2
	settle(3)
	controls_ok = controls_ok and game.finish == "chapter"
	await shot("chapter")
	send(KEY_E)
	controls_ok = controls_ok and game.run.level == 3
	await shot("fourth")
	game.run.pos = game.run.wicks[2]
	send(KEY_E)
	game.run.pos = game.run.seal
	game._physics_process(1.0/60.0)
	controls_ok = controls_ok and game.run.frost > 3.9
	await shot("ice")
	settle(1)
	send(KEY_E)
	await shot("fifth")
	settle(2)
	send(KEY_E)
	await shot("sixth")
	send(KEY_F11)
	await process_frame
	controls_ok = controls_ok and root.mode == Window.MODE_FULLSCREEN
	send(KEY_F11)
	await process_frame
	controls_ok = controls_ok and root.mode == Window.MODE_WINDOWED
	settle(2)
	controls_ok = controls_ok and game.finish == "all"
	await shot("clear")
	send(KEY_E)
	controls_ok = controls_ok and game.paused
	await shot("select")
	send(KEY_5)
	controls_ok = controls_ok and game.run.level == 4
	game.best.fill(3)
	game.best[4] = 2
	settle(3)
	controls_ok = controls_ok and game.finish == "all" and game.best.min() == 3
	await shot("perfect")
	game.best.fill(0)
	send(KEY_6)
	settle(1)
	controls_ok = controls_ok and game.finish.is_empty()
	send(KEY_E)
	controls_ok = controls_ok and game.run.level == 0
	print("hover + F / click / pause / immediate settlement / next well / level select = ",controls_ok)
	game.music.stop()
	for j in 8:
		await process_frame
	quit(0 if win and controls_ok else 1)

func settle(count: int) -> void:
	# Exercise the result screen separately from routes.gd's movement tests.
	game.run.pos = game.run.home
	game.run.loot = count
	game.run.elapsed = 8.4
	send(KEY_E)
