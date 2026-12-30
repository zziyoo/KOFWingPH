# Requires a verified palette asset or the separate geometric test project.
extends "res://tests/GodotPaletteAcceptance/editor.gd"

func export_to(path: String) -> void:
    # Headless Godot doesn't draw the editor's custom button hit regions.
    editor.call("Exchange", true)
    await wait_frames()
    var dialog := editor.find_children("*", "FileDialog", true, false).front() as FileDialog
    if not dialog or not dialog.visible:
        push_error("Missing picker")
        quit(1)
        return
    dialog.hide()
    dialog.file_selected.emit(path)
    await wait_frames()

func run() -> void:
    output = OS.get_environment("NEWKOF_RECORDING_EVIDENCE").replace("\\", "/").simplify_path()
    var profile := OS.get_user_data_dir().replace("\\", "/").simplify_path()
    var folder := profile.path_join("training_recordings")
    if not output.is_absolute_path() or not profile.begins_with(output + "/") or DirAccess.dir_exists_absolute(folder):
        push_error("Use a fresh private profile below NEWKOF_RECORDING_EVIDENCE.")
        quit(1)
        return
    DirAccess.make_dir_recursive_absolute(folder)
    var target := folder.path_join("old.json")
    var file := FileAccess.open(target, FileAccess.WRITE)
    file.store_string('{"schemaVersion":0}')
    file.close()
    var previous := FileAccess.get_sha256(target)
    change_scene_to_file("res://scenes/Game.tscn")
    await wait_frames(18)
    await tap(KEY_ENTER)
    for i in 5:
        await tap(KEY_DOWN)
    await tap(KEY_ENTER)
    await wait_frames(10)
    editor = root.find_child("PaletteEditor", true, false)
    if not editor:
        push_error("Palette editor not open")
        quit(1)
        return
    var allowed := profile.path_join("exchange.json")
    await export_to(allowed)
    await export_to(target)
    if not FileAccess.file_exists(allowed) or FileAccess.get_sha256(target) != previous:
        push_error("Palette export must allow exchange but preserve recordings.")
        quit(1)
        return
    print("[RecordingLibrary] PASS palette export protection")
    await finish()
