extends Node

# Observe one-shot creation in an explicit loopback demo. No player input,
# audio samples, file access or changes to the audio bus.
func _enter_tree() -> void:
    var args := OS.get_cmdline_user_args()
    if "--net-auto" in args and "--net-ip=127.0.0.1" in args:
        get_tree().node_added.connect(_observe)


func _observe(node: Node) -> void:
    if not node is AudioStreamPlayer or node.bus != "SFX" or node.stream == null:
        return
    var path: String = node.stream.resource_path
    if path in ["res://data/audio/battle/hit.wav", "res://data/audio/battle/guard.wav",
            "res://data/audio/battle/ko.wav"]:
        print("[RollbackSound] ", path.get_file().get_basename())
