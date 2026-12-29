extends SceneTree

# Put two untouched viewport readbacks side by side. Lossless WebP keeps the
# original pixels and is smaller in Git than the equivalent pair of PNG files.
const SHOTS := ["center", "left-wall", "right-wall", "spread", "apex"]
const SIZE := Vector2i(1280, 720)

func _initialize() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size() != 3:
        printerr("Expected two capture directories and an output directory")
        quit(2)
        return
    for stage in ["alley", "forest"]:
        var dest := args[2].path_join(stage)
        DirAccess.make_dir_recursive_absolute(dest)
        for quality in ["hd", "low"]:
            var key := "%s-%s" % [stage, quality]
            var left := args[0].path_join(key)
            var right := args[1].path_join(key)
            for shot in SHOTS:
                var name: String = shot if quality == "hd" else "low-" + shot
                var file: String = shot + ".png"
                if not pair(left.path_join(file), right.path_join(file), dest.path_join(name + ".webp")):
                    printerr("Capture mismatch ", key, " ", shot)
                    quit(1)
                    return
    quit()

func pair(left: String, right: String, dest: String) -> bool:
    var a := Image.load_from_file(left)
    var b := Image.load_from_file(right)
    if not a or not b or a.get_size() != SIZE or b.get_size() != SIZE:
        return false
    if a.get_format() != b.get_format() or a.get_data() == b.get_data():
        return false
    var output := Image.create_empty(SIZE.x * 2, SIZE.y, false, a.get_format())
    var rect := Rect2i(Vector2i.ZERO, SIZE)
    output.blit_rect(a, rect, Vector2i.ZERO)
    output.blit_rect(b, rect, Vector2i(SIZE.x, 0))
    if output.save_webp(dest, false) != OK:
        return false
    var check := Image.load_from_file(dest)
    check.convert(output.get_format())
    return check.get_data() == output.get_data()
