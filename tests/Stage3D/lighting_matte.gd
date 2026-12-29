# Test only. Replace the stage sprite with two known opaque backdrops.
# Equal RGB against both extremes identifies foreground independent of the set.
extends SceneTree

func _initialize():
    var scene = load("res://tests/Stage3D/Stage3DProbe.tscn").instantiate()
    root.add_child.call_deferred(scene)
    process_frame.connect(install_matte.bind(scene))


func install_matte(scene):
    var screen = scene.get_node_or_null("Game/Battle/StageVisual/StageComposite")
    if not screen or screen.material:
        return
    var white = OS.get_cmdline_user_args().has("--white-matte")
    var shader = Shader.new()
    shader.code = """shader_type canvas_item;
        render_mode unshaded;
        void fragment() { COLOR = vec4(vec3(%s), 1.0); }
        """ % ("1.0" if white else "0.0")
    var material = ShaderMaterial.new()
    material.shader = shader
    screen.material = material
    print("[Matte] ", "white" if white else "black")
