# Run like editor.gd in a fresh, private APPDATA below NEWKOF_PALETTE_EVIDENCE.
extends "res://tests/GodotPaletteAcceptance/editor.gd"

# Frozen v1 exchange example from docs/CHARACTER_PALETTE_EDITOR.md.
const LEGACY := {
    "schemaVersion": 1,
    "fighterId": "TerryStrongRisingTackle",
    "visualId": "terry98-mvp-d-default",
    "resourceVersion": "a5fd4ddd2f98cca0fadc2ab351351e23c7d8e4210b22e60e3350cd188e818cfb",
    "name": "Lagoon",
    "changes": {"body": {"10": "#14BCCF", "11": "#006874"}, "wave": {"58": "#40F8C0"}}
}
const LONG_NAME := "训练配色训练配色训练配色训练配色训练配色训练配色"

func fail(reason: String) -> void:
    push_error(reason)
    quit(1)

func run() -> void:
    output = OS.get_environment("NEWKOF_PALETTE_EVIDENCE").replace("\\", "/").simplify_path()
    var profile := OS.get_user_data_dir().replace("\\", "/").simplify_path()
    var folder := profile.path_join("palettes/v1").path_join(LEGACY.fighterId.sha256_text())
    if not output.is_absolute_path() or not profile.begins_with(output + "/") or DirAccess.dir_exists_absolute(folder):
        fail("Use a fresh private APPDATA under NEWKOF_PALETTE_EVIDENCE.")
        return
    if DirAccess.make_dir_recursive_absolute(folder) != OK:
        fail("Could not create private fixture")
        return
    var legacy := JSON.stringify(LEGACY)
    var fixtures := {
        "1.json": legacy.replace(LEGACY.resourceVersion, "old-resource"),
        "2.json": legacy,
        "3.json": "{truncated",
    }
    for file in fixtures:
        var handle := FileAccess.open(folder.path_join(file), FileAccess.WRITE)
        handle.store_string(fixtures[file])
        handle.close()

    change_scene_to_file("res://scenes/Game.tscn")
    await wait_frames(18)
    await tap(KEY_ENTER)
    for i in 5:
        await tap(KEY_DOWN)
    await tap(KEY_ENTER)
    await wait_frames(10)
    editor = root.find_child("PaletteEditor", true, false)
    if not editor:
        fail("Editor did not open")
        return
    await tap(KEY_SPACE)
    await capture("unreadable")
    await tap(KEY_S, true) # Initial invalid slot must fall back to read-only.
    await click(733, 107) # Valid v1 slot 2.
    await click(656, 107) # Unreadable slots must not displace it.
    await click(816, 107)
    await capture("legacy")
    await click(480, 633) # Copy must skip 1, 2 and 3.
    await fill(198, 638, LONG_NAME)
    await tap(KEY_S, true)
    await capture("copied")
    var copy := folder.path_join("4.json")
    var saved = JSON.parse_string(FileAccess.get_file_as_string(copy))
    if not saved is Dictionary or saved.get("name") != LONG_NAME or saved.get("changes") != LEGACY.changes:
        fail("Legacy changes or 24-character name did not survive copy")
        return
    await select_file(919, folder.path_join("1.json")) # Export cannot target a stored slot.
    await fill(1140, 546, "123ABC")
    await select_file(764, folder.path_join("1.json")) # Rejection must preserve edit history.
    await tap(KEY_Z, true)
    await tap(KEY_S, true)
    if JSON.parse_string(FileAccess.get_file_as_string(copy)) != saved:
        fail("Undo changed copied preset")
        return
    await tap(KEY_Y, true)
    await tap(KEY_S, true)
    saved.changes.body["10"] = "#123ABC"
    if JSON.parse_string(FileAccess.get_file_as_string(copy)) != saved:
        fail("Redo failed to update the valid copied preset")
        return
    await capture("redo")
    # A file created after the slot scan must not be overwritten as a blank.
    await click(971, 107)
    fixtures["5.json"] = legacy
    var late := FileAccess.open(folder.path_join("5.json"), FileAccess.WRITE)
    late.store_string(legacy)
    late.close()
    await tap(KEY_S, true)
    await capture("late-file")
    for file in fixtures:
        var hash_before: String = fixtures[file].sha256_text()
        var hash_after := FileAccess.get_sha256(folder.path_join(file))
        print("[LegacySlots] ", file, " before=", hash_before, " after=", hash_after)
        if hash_before != hash_after:
            fail("Existing slot was overwritten: " + file)
            return
    if DirAccess.get_files_at(folder).size() != 5:
        fail("Unexpected files after save")
        return
    print("[LegacySlots] PASS v1, invalid slots, copy, undo, redo, late file")
    await finish()
