extends SceneTree

func _initialize() -> void:
	call_deferred("check")

func check() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 2 or not args[1].is_valid_int() or not (args[0] in ["write","read"]):
		quit(2)
		return
	var game = load("res://well.tscn").instantiate()
	game.legacy_path = "user://test-old-" + args[1] + ".cfg"
	game.record_path = "user://test-records-" + args[1] + ".cfg"
	if args[0] == "write" and FileAccess.file_exists(game.record_path):
		quit(2)
		return
	root.add_child(game)
	game.set_physics_process(false)
	if args[0] == "write":
		var r = game.run
		for i in 40:
			r.tick(1.0/60,1,false)
		r.use()
		r.hook(0)
		for i in 35:
			r.tick(1.0/60,-1,false)
		var key := InputEventKey.new()
		key.pressed = true
		key.keycode = KEY_E
		game._input(key)
		game._input(key)
		if r.state != "safe" or game.run.level != 1 or not FileAccess.file_exists(game.record_path):
			quit(1)
			return
	elif game.best[0] == 1:
		DirAccess.remove_absolute(ProjectSettings.globalize_path(game.record_path))
	var ok: bool = game.best == [1,0,0,0,0,0] and game.run.level == 1 and game.fastest[0] > 0.0
	print("record ",args[0]," ",game.best," ",game.fastest)
	quit(0 if ok else 1)
