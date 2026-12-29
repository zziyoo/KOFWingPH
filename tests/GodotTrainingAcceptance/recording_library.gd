# Requires an empty private profile. Exercises the real game, LineEdit and menus.
extends "res://tests/GodotPaletteAcceptance/editor.gd"

const FOLDER := "user://training_recordings"
const FILE := FOLDER + "/A特瑞Wj.json"
var texts: Array = []

func fail(reason: String) -> void:
    push_error(reason)
    quit(1)

func visible_text(key: String) -> bool:
    for label in root.find_children("*", "Label", true, false):
        if label.is_visible_in_tree():
            for table in texts:
                if table.has(key) and label.text == table[key]:
                    return true
    return false

func keys(sequence: Array) -> void:
    for key in sequence:
        await tap(key)

func enter_name() -> bool:
    var field := root.gui_get_focus_owner() as LineEdit
    if not field:
        return false
    field.clear()
    for code in "A特瑞Wj".to_utf32_buffer().to_int32_array():
        for pressed in [true, false]:
            var event := InputEventKey.new()
            event.pressed = pressed
            event.keycode = code if code < 128 else KEY_NONE
            event.unicode = code if pressed else 0
            Input.parse_input_event(event)
            await wait_frames(2)
    return field.text == "A特瑞Wj"

func run() -> void:
    output = OS.get_environment("NEWKOF_RECORDING_EVIDENCE").replace("\\", "/").simplify_path()
    var profile := OS.get_user_data_dir().replace("\\", "/").simplify_path()
    if not output.is_absolute_path() or not profile.begins_with(output + "/") or DirAccess.dir_exists_absolute(FOLDER):
        return fail("Use a fresh private profile below NEWKOF_RECORDING_EVIDENCE.")
    for lang in ["en", "zh_CN"]:
        texts.append(JSON.parse_string(FileAccess.get_file_as_string("res://data/localization/" + lang + ".json")))
    change_scene_to_file("res://scenes/Game.tscn")
    await wait_frames(20)
    await keys([KEY_ENTER, KEY_S, KEY_S, KEY_S, KEY_ENTER, KEY_J, KEY_J, KEY_ENTER])
    await wait_frames(340)
    await tap(KEY_F7)
    await wait_frames(36)
    await keys([KEY_F7, KEY_ESCAPE, KEY_DOWN, KEY_ENTER, KEY_TAB, KEY_F11, KEY_ENTER])
    if not await enter_name():
        return fail("Stopped clip cannot be named from Frame tools.")
    await keys([KEY_F7, KEY_F10, KEY_ESCAPE])
    if FileAccess.file_exists(FILE) or not visible_text("library.save"):
        return fail("Esc must cancel only the name dialog.")
    await tap(KEY_ENTER)
    if not await enter_name():
        return fail("Name entry consumed navigation / fight keys.")
    await tap(KEY_ENTER)
    if not FileAccess.file_exists(FILE):
        return fail("No saved clip after confirmation.")
    var saved := FileAccess.get_file_as_string(FILE)
    var clip = JSON.parse_string(saved)
    if clip.frameCount != 40 or clip.frames.size() != 40:
        return fail("Paused shortcuts changed clip length.")
    # Select the same file in the occupied slot, then attempt a duplicate save.
    await tap(KEY_ENTER)
    if not visible_text("library.Occupied"):
        return fail("Occupied in-memory slot was not protected.")
    await keys([KEY_UP, KEY_ENTER])
    if not await enter_name():
        return fail("Cannot name a second save.")
    await tap(KEY_ENTER)
    if not visible_text("library.Exists"):
        return fail("Duplicate save was not rejected.")
    if not root.gui_get_focus_owner() is LineEdit:
        return fail("Rejected name cannot be corrected with the keyboard.")
    await keys([KEY_ESCAPE, KEY_ESCAPE, KEY_TAB, KEY_ESCAPE, KEY_DOWN, KEY_DOWN, KEY_ENTER])
    await wait_frames(10)
    # Real re-selection, no application restart. Pick the same seats again.
    await keys([KEY_J, KEY_J, KEY_ENTER])
    await wait_frames(340)
    var old := FOLDER + "/B.json"
    var handle := FileAccess.open(old, FileAccess.WRITE)
    var data: Dictionary = clip.duplicate(true)
    data.schemaVersion = 0
    handle.store_string(JSON.stringify(data))
    handle.close()
    var before := FileAccess.get_sha256(old)
    await keys([KEY_ESCAPE, KEY_DOWN, KEY_ENTER, KEY_F11, KEY_DOWN, KEY_DOWN, KEY_ENTER])
    if not visible_text("library.Version"):
        return fail("Old recording was not rejected in the new training session.")
    await keys([KEY_UP, KEY_ENTER])
    if not visible_text("library.loaded"):
        return fail("Named recording did not load into the new session.")
    await keys([KEY_ESCAPE, KEY_ESCAPE, KEY_ESCAPE, KEY_F9])
    await wait_frames(90)
    await keys([KEY_ESCAPE, KEY_DOWN, KEY_ENTER, KEY_F11, KEY_ENTER])
    if not visible_text("library.Busy"):
        return fail("Looping playback must block save.")
    if FileAccess.get_file_as_string(FILE) != saved or FileAccess.get_sha256(old) != before or DirAccess.get_files_at(FOLDER).size() != 2:
        return fail("An existing recording changed or an extra file was created.")
    print("[RecordingLibrary] PASS cancel, Unicode, duplicate, occupied, reselect, old version, load, loop")
    await finish()
