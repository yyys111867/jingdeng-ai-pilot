extends SceneTree

func _initialize() -> void:
	call_deferred("check")

func check() -> void:
	var stamp := str(Time.get_ticks_usec()) + "-" + str(OS.get_process_id())
	var old := "user://test-three-" + stamp + ".cfg"
	var fresh := "user://test-six-" + stamp + ".cfg"
	var config := ConfigFile.new()
	for i in 3:
		config.set_value("haul",str(i),3)
		config.set_value("time",str(i),7.25+i)
	config.set_value("options","mute",true)
	if config.save(old) != OK:
		quit(1)
		return
	var game = open_game(old,fresh)
	var ok: bool = game.best == [3,3,3,0,0,0] and game.run.level == 3 and game.muted
	ok = ok and game.run.note.contains("上篇已通关") and not game.paused
	print("imported legacy ",game.best," next=",game.run.level+1)
	for i in range(3,6):
		game._restart(i)
		game.run.pos = game.run.home
		game.run.loot = 1
		game.run.elapsed = 6.3
		game.run.use()
		game._settle()
	ok = ok and game.finish == "all"
	game.free()
	game = open_game(old,fresh)
	ok = ok and game.best == [3,3,3,1,1,1] and game.paused and game._status().contains("已通关")
	ok = ok and game.fastest[1] == 8.25 and FileAccess.file_exists(fresh)
	print("reloaded ",game.best," status=",game._status())
	game.free()
	var old_file := ConfigFile.new()
	ok = ok and old_file.load(old)==OK and not old_file.has_section_key("haul","3")
	DirAccess.remove_absolute(ProjectSettings.globalize_path(old))
	DirAccess.remove_absolute(ProjectSettings.globalize_path(fresh))
	quit(0 if ok else 1)

func open_game(old: String,fresh: String) -> Node:
	var game = load("res://well.tscn").instantiate()
	game.legacy_path = old
	game.record_path = fresh
	root.add_child(game)
	game.set_physics_process(false)
	return game
