extends SceneTree
# Saves the reference logos as PNG for the program in this folder.
# godot_console --headless --script art-src/logos/to_png.gd -- "ref images/faction title logo" <folder for ref_*.png>
func _init():
	var a = OS.get_cmdline_user_args()
	for n in [["advent title logo.jpg", "advent"], ["justice title logo.webp", "justice"], ["promise title logo.png", "promise"]]:
		var i = Image.load_from_file(a[0].path_join(n[0]))
		i.convert(Image.FORMAT_RGBA8)
		if i.get_width() > 1300: i.resize(i.get_width() / 2, i.get_height() / 2, Image.INTERPOLATE_LANCZOS)
		i.save_png(a[1].path_join("ref_" + n[1] + ".png"))
	quit()
