extends Node

# Autoloaded in the temporary project only. Sample after the normal game
# update, including paused redraws and the last pose of fast-forward batches.
func _ready() -> void:
    process_priority = 200


func _process(_delta: float) -> void:
    var battle := get_node_or_null("/root/Game/Battle")
    if battle == null:
        return
    var mask := 0
    for node in battle.find_children("CharacterMotionBlur", "ColorRect", true, false):
        if not node.is_visible_in_tree():
            continue
        var bit := 1 if battle.get_node("Fighter1").is_ancestor_of(node) else 2
        if bit == 2:
            assert(battle.get_node("Fighter2").is_ancestor_of(node))
        assert((mask & bit) == 0 and node.material is ShaderMaterial)
        assert(node.material.get_shader_parameter("travel").length() > 0)
        mask |= bit
    print("[MatchDraw] %d %d %d %d" % [battle.get("CurrentLogicFrame"),
        battle.get_node("CombatFx").get("ActiveSparks"), int(battle.get("ManagedPaused")), mask])
