extends SceneTree

# Use a directly captured SubViewport frame. The thumbnail never enters the match renderer.
func _initialize() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size() != 2:
        printerr("Expected source PNG and destination PNG")
        quit(2)
        return
    var source := Image.load_from_file(args[0])
    if source == null or source.is_empty():
        quit(1)
        return
    source.resize(560, 315, Image.INTERPOLATE_LANCZOS)
    source.convert(Image.FORMAT_RGB8)
    quit(source.save_png(args[1]))
