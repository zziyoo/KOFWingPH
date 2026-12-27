extends SceneTree

func _initialize():
	call_deferred("check_channels")

func check_channels():
	var audio = load("res://scripts/Game/GameAudio.cs").new()
	root.add_child(audio)
	audio.Initialize()
	var sound = "res://data/characters/terry98-mvp-d-mode1/sounds/10-9.wav"
	audio.ChannelSfx(0, 10, sound, 0.0)
	var first = audio.get_children()[-1]
	audio.ChannelSfx(1, 10, sound, 0.0)
	var other = audio.get_children()[-1]
	audio.ChannelSfx(0, 10, sound, 0.0)
	var replacement = audio.get_children()[-1]
	var ok = not first.playing and other.playing and replacement.playing
	audio.Sfx(sound, 0.0)
	ok = ok and other.playing and replacement.playing and audio.get_children()[-1].playing
	print("[ImportAudioChannel] sameSeatReplaced=", not first.playing,
		" otherSeatPreserved=", other.playing, " ok=", ok)
	audio.Shutdown()
	audio.queue_free()
	await process_frame
	await process_frame
	# The audio server consumes stop/free commands on its mixer thread.
	await create_timer(0.2).timeout
	quit(0 if ok else 1)
