# Run with a private, initially empty Godot user directory. See the test report.
extends SceneTree

var output: String
var editor: Control

func _initialize() -> void:
    call_deferred("run")

func wait_frames(n: int = 3) -> void:
    for i in n:
        await process_frame

func tap(code: Key, ctrl: bool = false) -> void:
    for state in [true, false]:
        var k := InputEventKey.new()
        k.pressed = state
        k.keycode = code
        k.physical_keycode = code
        k.ctrl_pressed = ctrl
        Input.parse_input_event(k)
        await wait_frames(2)

func click(x: int, y: int) -> void:
    for state in [true, false]:
        var m := InputEventMouseButton.new()
        m.position = Vector2(x, y)
        m.global_position = m.position
        m.button_index = MOUSE_BUTTON_LEFT
        m.pressed = state
        Input.parse_input_event(m)
        await wait_frames(2)

func fill(x: int, y: int, value: String) -> void:
    await click(x, y)
    var field := root.gui_get_focus_owner() as LineEdit
    if not field:
        push_error("No input at %d, %d" % [x, y])
        quit(1)
        return
    field.clear()
    field.insert_text_at_caret(value)
    await tap(KEY_ENTER)

func capture(label: String) -> void:
    await wait_frames(3)
    await RenderingServer.frame_post_draw
    var result := root.get_texture().get_image().save_png(output.path_join(label + ".png"))
    print("[EditorTest] ", label, " ", error_string(result))

func finish() -> void:
    current_scene.call("PrepareQuit")
    await wait_frames(30)
    quit()

func select_file(x: int, path: String) -> void:
    await click(x, 635)
    var dialog := editor.find_children("*", "FileDialog", true, false).front() as FileDialog
    if not dialog or not dialog.visible:
        push_error("Missing picker")
        quit(1)
        return
    dialog.hide()
    dialog.file_selected.emit(path)
    await wait_frames()

func run() -> void:
    output = OS.get_environment("NEWKOF_PALETTE_EVIDENCE")
    if output.is_empty() or not OS.get_user_data_dir().replace("\\", "/").begins_with(output + "/"):
        push_error("Use a private APPDATA under NEWKOF_PALETTE_EVIDENCE.")
        quit(1)
        return
    change_scene_to_file("res://scenes/Game.tscn")
    await wait_frames(18)
    await tap(KEY_ENTER)
    for i in 5:
        await tap(KEY_DOWN)
    await capture("menu")
    await tap(KEY_ENTER)
    await wait_frames(10)
    editor = root.find_child("PaletteEditor", true, false)
    if not editor:
        push_error("Editor did not open")
        quit(1)
        return
    await tap(KEY_SPACE)
    if "--exchange" in OS.get_cmdline_user_args():
        var path := output.path_join("lagoon.json")
        await select_file(919, path)
        var saved := FileAccess.get_file_as_string(path)
        var preset: Dictionary = JSON.parse_string(saved)
        if preset.get("name") != "Lagoon" or preset.changes.body["10"] != "#14BCCF":
            push_error("Export mismatch")
            quit(1)
            return
        await click(816, 107)
        await select_file(764, path)
        await capture("import")
        var invalid := FileAccess.open(output.path_join("invalid.json"), FileAccess.WRITE)
        invalid.store_string(saved.replace("#14BCCF", "#00112233"))
        invalid.close()
        await select_file(764, output.path_join("invalid.json"))
        await capture("rejected")
        await click(1141, 634)
        await click(1143, 166)
        await capture("reset-group")
        await click(615, 636)
        var confirm := editor.find_children("*", "ConfirmationDialog", true, false).front() as ConfirmationDialog
        confirm.get_ok_button().pressed.emit()
        await wait_frames()
        await capture("deleted")
        await click(654, 427)
        await fill(990, 474, "126")
        await capture("single-rgb")
        await click(555, 427)
        await fill(990, 473, "215")
        await capture("single-hsv")
        await click(1065, 39)
        await click(555, 108)
        await capture("original-slot")
        await finish()
        return
    if "--reload" in OS.get_cmdline_user_args():
        await capture("restart")
        await click(1040, 40)
        await capture("reset")
        await tap(KEY_Z, true)
        await capture("undo-reset")
        await click(1161, 632)
        await click(464, 110)
        await capture("mode2")
        await click(464, 110)
        await capture("rb2")
        await finish()
        return
    await capture("before")
    await click(959, 428)
    await fill(1140, 546, "14BCCF")
    await fill(198, 638, "Lagoon")
    await capture("after")
    await click(850, 40)
    await click(850, 40)
    await capture("undo")
    await click(952, 40)
    await click(952, 40)
    await capture("redo")
    await click(680, 165)
    await click(751, 475)
    await capture("wave")
    await click(580, 246)
    await click(794, 475)
    await capture("flame")
    await click(1120, 637)
    await capture("saved")
    await click(480, 633)
    await click(555, 160)
    await click(1050, 36)
    await click(640, 427)
    await fill(1140, 546, "D85EFF")
    await fill(198, 638, "Orchid")
    await click(1113, 630)
    await capture("second")
    await click(180, 558)
    await click(180, 558)
    await capture("attack")
    await click(180, 558)
    await capture("hurt")
    await finish()
