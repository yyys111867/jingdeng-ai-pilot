extends SceneTree

func _initialize() -> void:
	var out := FileAccess.open("res://../Builds/Godot-SixWells/Godot-NOTICES.txt",FileAccess.WRITE)
	if not out:
		quit(1)
		return
	out.store_line("Godot Engine   https://godotengine.org")
	out.store_line(Engine.get_license_text())
	for component in Engine.get_copyright_info():
		out.store_line("\n" + component.name)
		for part in component.parts:
			for line in part.copyright:
				out.store_line("Copyright " + line)
			out.store_line(part.license)
	var licenses := Engine.get_license_info()
	for name in licenses:
		out.store_line("\n" + name + "\n" + licenses[name])
	out.close()
	quit()
