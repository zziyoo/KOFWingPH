"""Exercise the player's actual entry point, without touching any live profile or package.

Linux CI: set NEWKOF_GODOT (and optionally NEWKOF_PROJECT) for an imported and
compiled checkout, or NEWKOF_GAME for a staged Linux release. A second export,
NEWKOF_TOURNAMENT, enables the permanent policy test. No copyrighted fixtures.
"""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
from external_resources import encode, example, music, seal, variant

GODOT = os.getenv("NEWKOF_GODOT")
GAME = os.getenv("NEWKOF_GAME")
LOCKED = os.getenv("NEWKOF_TOURNAMENT")
PROJECT = Path(os.getenv("NEWKOF_PROJECT", ROOT)).resolve()


def load(file):
    return json.loads(file.read_text(encoding="utf-8-sig"))


def tap(frame, key):
    return [f"--ui-key={frame}:down:{key}", f"--ui-key={frame+1}:up:{key}"]


def rows(output, name):
    prefix = f"[{name}] "
    return [json.loads(line[len(prefix):]) for line in output.splitlines() if line.startswith(prefix)]


def bgm(directory, pack_id, *slots):
    directory.mkdir(parents=True)
    (directory / "track.wav").write_bytes((Boot.template / "audio/menu.wav").read_bytes())
    (directory / "pack.json").write_bytes(encode(dict(schemaVersion=1, id=pack_id, version="1.0.0",
                                                    bgm={slot: "track.wav" for slot in slots})))
    return seal(directory)


def mutate(directory, file, keys, value):
    data = current = load(directory / file)
    for key in keys[:-1]:
        current = current[key]
    current[keys[-1]] = value
    (directory / file).write_bytes(encode(data))
    if file != "pack.json":
        seal(directory)


@unittest.skipUnless(sys.platform.startswith("linux") and (GODOT or GAME),
                     "Requires a Linux Godot build with isolated XDG_DATA_HOME")
class Boot(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        work = tempfile.TemporaryDirectory()
        cls.addClassCleanup(work.cleanup)
        cls.template = Path(work.name) / "signal-demo"
        cls.digest = example(cls.template)
        cls.builtins = sum(not row.get("hidden") for row in load(ROOT / "data/roster.json")["characters"])
        cls.stages = len(list((ROOT / "data/stages").glob("*.json")))

    def setUp(self):
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        self.base = Path(work.name)
        self.profile = self.base / "godot/app_userdata/NewKOF"
        self.mods = self.profile / "mods"
        self.mods.mkdir(parents=True)
        self.env = dict(os.environ, HOME=str(self.base), XDG_DATA_HOME=str(self.base),
                        XDG_CACHE_HOME=str(self.base / "cache"), XDG_CONFIG_HOME=str(self.base / "config"))

    def install(self, name="signal-demo"):
        return shutil.copytree(self.template, self.mods / name)

    def boot(self, *args, status=0, frames=1500, exe=None, engine_args=()):
        exe = exe or GAME
        entry = [str(Path(exe).resolve())] if exe else [GODOT, "--path", str(PROJECT)]
        command = [*entry, "--headless", "--fixed-fps", "60", "--quit-after", str(frames), *engine_args, "--", *args]
        result = subprocess.run(command, cwd=self.base, env=self.env, timeout=90, stdout=subprocess.PIPE,
                                stderr=subprocess.STDOUT, text=True, errors="replace")
        output = result.stdout
        self.assertEqual(result.returncode, status, output[-5000:])
        self.assertNotIn("Unhandled exception", output)
        if "ERROR:" in output:
            start = output.index("ERROR:")
            self.fail(output[start:start+2450])
        return output

    def test_unmodified_boot_and_existing_input_migration(self):
        bindings = self.profile / "input_bindings.json"
        bindings.write_bytes(encode(dict(schemaVersion=2, p1=dict(HeavyKick=["V"]), menu=dict(Confirm=["Enter"]))))
        out = self.boot("--ui-quit-frame=90")
        self.assertIn(f"packs=0 rejected=0 fighters={self.builtins} stages={self.stages}", out)
        self.assertIn("path=res://data/audio/bgm/menu.mp3", out)
        self.assertIn("[Bindings] schema=2", out)
        saved = load(bindings)
        self.assertEqual(6, saved["schemaVersion"])
        self.assertEqual(["V"], saved["p1"]["HeavyKick"])
        self.install()
        out = self.boot("--ui-quit-frame=90")
        self.assertIn("packs=1 rejected=0", out)
        self.assertEqual(saved, load(bindings))

    def test_rejection_reasons_and_page_navigation(self):
        self.install()
        for i in range(6):
            (self.mods / f"incomplete{i}").mkdir()
        out = self.boot("--ui-menu-audit", "--ui-flow-audit", "--ui-quit-frame=100",
                        *tap(12, "Enter"), *tap(22, "Right"), *tap(48, "Right"), *tap(73, "Escape"))
        screens = {r["render"]: r["screen"] for r in rows(out, "FlowAudit")}
        self.assertEqual(["ResourcePacks", "ResourcePacks", "MainMenu"], [screens[k] for k in (30, 60, 90)])
        labels = {r["render"]: [item["text"] for item in r["labels"]] for r in rows(out, "MenuAudit")}
        self.assertTrue(any("signal-demo" in text for text in labels[30]))
        self.assertTrue(any("incomplete5" in text and "pack.json" in text for text in labels[60]))

    def test_discovery_fingerprint_and_legacy_settings(self):
        self.install("renamed")
        settings = self.profile / "settings.json"
        before = encode(dict(language="en", masterVolume=42, bgmVolume=17, foreignKey="kept"))
        settings.write_bytes(before)
        out = self.boot("--check-packs")
        self.assertIn(f"accepted id=signal-demo version=1.0.0 sha256={self.digest}", out)
        expected = hashlib.sha256(f"signal-demo 1.0.0 {self.digest}\n".encode()).hexdigest()
        self.assertIn(f"fighters={self.builtins+1} stages={self.stages+1} externalSha256={expected}", out)
        out = self.boot("--ui-menu-audit", "--ui-flow-audit", "--ui-quit-frame=92",
                        *tap(12, "Enter"), *tap(22, "Right"), *tap(45, "Escape"))
        self.assertEqual(["ResourcePacks", "MainMenu"], [r["screen"] for r in rows(out, "FlowAudit")
                                                       if r["render"] in (30, 60)])
        labels = [item["text"] for r in rows(out, "MenuAudit") for item in r["labels"]]
        for value in ("RESOURCE PACKS", self.digest, expected, str(self.mods)):
            self.assertTrue(any(value in text for text in labels), (value, labels))
        self.assertEqual(settings.read_bytes(), before)

    def test_training_pvp_cpu_and_team(self):
        self.install()
        for mode, key_frame, mode_name in (("training", 98, "Training"), ("pvp", 44, "Duel"),
                                           ("cpu", 62, "Cpu"), ("team", 80, "Team")):
            with self.subTest(mode=mode):
                pause = [*tap(540, "Escape"), *tap(565, "Up"), *tap(584, "Up"), *tap(608, "Enter"),
                         "--ui-move-list-audit"] if mode == "training" else []
                out = self.boot(f"--ui-auto-start={mode}", *tap(key_frame, "A"), "--ui-auto-stage=signal-lab", *pause,
                                "--ui-flow-audit", "--ui-quit-frame=720", "--sprite-load-audit", "--audio-audit",
                                "--ui-logic-key=15:down:J", "--ui-logic-key=17:up:J")
                battle = next(r for r in rows(out, "FlowAudit") if r["screen"] == "Battle")
                self.assertEqual((mode_name, "signal-lab"), (battle["mode"], battle["stage"]))
                self.assertEqual("SignalPilot", battle["team1"][0] if mode == "team" else battle["p1"])
                self.assertIn("path=pack://signal-demo/pilot/atlas-000.png", out)
                for slot, loop in (("menu", True), ("select", False), ("lab", True)):
                    self.assertIn(f"[Bgm] path=pack://signal-demo/audio/{slot}.wav loop={loop}", out)
                if mode == "training":
                    self.assertIn("move=StandLightPunch seat=0 sound=pack://signal-demo/audio/sample.wav", out)
                    self.assertIn("[MvpPause] move-list", out)
                    labels = [item["text"] for row in rows(out, "MoveListAudit") for item in row["labels"]]
                    self.assertTrue(any("信标" in label for label in labels))
                    self.assertIn("Stand Light Punch", labels)

    def test_resource_page_preserves_offline_network_menu(self):
        self.install()
        out = self.boot("--ui-flow-audit", "--ui-menu-audit", "--ui-quit-frame=255",
                        *tap(12, "Enter"), *tap(22, "Right"), *tap(45, "Escape"),
                        *tap(70, "Up"), *tap(90, "Up"), *tap(110, "Enter"),
                        *tap(165, "Escape"), *tap(200, "Left"))
        states = {r["render"]: r for r in rows(out, "FlowAudit")}
        self.assertEqual("ResourcePacks", states[30]["screen"])
        self.assertEqual("MainMenu", states[60]["screen"])
        self.assertEqual("Network", states[120]["screen"])
        self.assertEqual("empty", states[120]["netStatus"])
        self.assertEqual("MainMenu", states[180]["screen"])
        self.assertEqual("ResourcePacks", states[210]["screen"])

    def test_network_menu_opens_official_friend_room_and_returns(self):
        self.install()
        out = self.boot("--ui-flow-audit", "--ui-net-menu-probe", "--ui-quit-frame=440",
                        *tap(12, "Enter"), *tap(22, "Right"), *tap(45, "Escape"),
                        *tap(70, "Up"), *tap(90, "Up"), *tap(110, "Enter"),
                        *tap(135, "Down"), *tap(155, "Right"), *tap(175, "Down"),
                        *tap(195, "Right"), *tap(215, "Down"), *tap(235, "Right"),
                        *tap(255, "Down"), *tap(275, "Down"), *tap(295, "Enter"))
        self.assertIn("[NetMenu] entered delay=3 window=9 transport=Reliable", out)
        self.assertIn("[NetMenu] back to shell", out)
        self.assertGreaterEqual(out.count("packs=1 rejected=0"), 2)
        self.assertNotIn("[LAN] bound", out)

    def test_english_network_menu_return(self):
        self.install()
        (self.profile / "settings.json").write_bytes(encode(dict(language="en")))
        out = self.boot("--ui-flow-audit", "--ui-menu-audit", "--ui-net-menu-probe", "--ui-quit-frame=260",
                        *tap(12, "Enter"), *tap(22, "Right"), *tap(45, "Escape"), *tap(70, "Up"),
                        *tap(90, "Up"), *tap(110, "Enter"), *tap(135, "Up"), *tap(155, "Enter"))
        self.assertIn("[NetMenu] entered delay=2 window=8 transport=Redundant", out)
        self.assertIn("[NetMenu] back to shell", out)
        self.assertIn("Open friend room", out)
        self.assertNotIn("[LAN] bound", out)

    def test_network_menu_blocks_research_override(self):
        self.install()
        out = self.boot("--ui-flow-audit", "--ui-net-menu-probe", "--ui-quit-frame=210",
                        "--ui-e5=walls", *tap(12, "Enter"), *tap(22, "Right"), *tap(45, "Escape"), *tap(70, "Up"),
                        *tap(90, "Up"), *tap(110, "Enter"), *tap(135, "Up"), *tap(155, "Enter"))
        self.assertIn("[MvpScreen] Network", out)
        self.assertNotIn("[NetMenu] entered", out)
        self.assertNotIn("[LAN] bound", out)

    def test_external_training_review_keeps_live_frame_and_checks_replay(self):
        self.install()
        out = self.boot("--ui-auto-start=training", *tap(98, "A"), "--ui-auto-stage=signal-lab",
                        "--ui-flow-audit", "--ui-quit-frame=750", "--no-preload",
                        "--ui-logic-key=15:down:J", "--ui-logic-key=17:up:J",
                        *tap(530, "F3"), *tap(565, "F12"), *tap(610, "Home"),
                        *tap(640, "End"), *tap(670, "Escape"), *tap(710, "F10"))
        states = {r["render"]: r for r in rows(out, "FlowAudit")}
        live = states[540]["logic"]
        self.assertEqual(("SignalPilot", "signal-lab"), (states[540]["p1"], states[540]["stage"]))
        self.assertTrue(states[570]["reviewVerified"])
        self.assertTrue(states[630]["reviewVerified"])
        self.assertTrue(states[660]["reviewVerified"])
        self.assertEqual(live, states[690]["logic"])
        self.assertFalse(states[690]["review"])
        self.assertEqual(live + 1, states[720]["logic"])

    def test_fixed_fps_quit_during_audio_shutdown(self):
        self.install()
        # Interrupt the ordinary 30-frame UI drain. The real-time mixer must release
        # both the loaded track and the built-in one-shots before engine teardown.
        out = self.boot("--ui-auto-start=pvp", *tap(44, "A"), "--ui-auto-stage=signal-lab",
                        "--ui-quit-frame=720", frames=724)
        self.assertIn("[MvpScreen] Battle", out)
        self.assertIn("[Bgm] path=pack://signal-demo/audio/lab.wav", out)
        self.assertNotIn("ObjectDB instances were leaked", out)

    def test_builtin_stage_priority_and_same_track_loop_mode(self):
        bgm(self.mods / "general", "general", "menu", "select", "battle")
        music(self.mods / "specific", "stage:wing-twin-dragon-tower", self.template / "audio/lab.wav")
        out = self.boot("--ui-auto-start=pvp", "--ui-quit-frame=450")
        self.assertIn("[MvpStage] id=wing-twin-dragon-tower", out)
        self.assertIn("path=pack://general/track.wav loop=True", out)
        self.assertIn("path=pack://general/track.wav loop=False", out)
        self.assertIn("path=pack://specific/track.wav loop=True", out)
        (self.mods / "specific").rename(self.base / "outside")
        out = self.boot("--ui-auto-start=pvp", "--ui-quit-frame=450")
        self.assertEqual(2, out.count("path=pack://general/track.wav loop=True"))

    @unittest.skipUnless(shutil.which("ffmpeg"), "MP3 fixture needs ffmpeg")
    def test_silent_mp3(self):
        directory = self.mods / "mp3"
        directory.mkdir()
        subprocess.run(["ffmpeg", "-loglevel", "error", "-i", str(self.template / "audio/menu.wav"),
                        "-c:a", "libmp3lame", str(directory / "silence.mp3")], check=True, timeout=10)
        (directory / "pack.json").write_bytes(encode(dict(schemaVersion=1, id="mp3", version="1.0.0",
                                                        bgm=dict(menu="silence.mp3"))))
        seal(directory)
        self.assertIn("path=pack://mp3/silence.mp3 loop=True", self.boot("--ui-quit-frame=90"))

    def test_variant_with_explicit_builtin_dependency(self):
        directory = self.mods / "variant"
        original = load(ROOT / "data/roster.json")["characters"][0]
        variant(directory, original["fighterId"], "SignalVariant", "Variant")
        self.assertIn("p1=SignalVariant", self.boot("--ui-auto-start=training", *tap(98, "A"), "--ui-quit-frame=495"))
        for bad in ("Krizalid", "SignalPilot", "res://custom"):
            mutate(directory, "pack.json", ["characters", 0, "useVisualsFrom"], bad)
            self.assertIn("rejected variant", self.boot("--check-packs", status=1))

    def test_atomic_rejection_of_bad_data(self):
        # All invalid packs claim the healthy pack's IDs. If one leaks a partial record the healthy pack breaks.
        self.install("healthy")
        cases = [
            ("invalid-schema", "pack.json", ["schemaVersion"], 9),
            ("invalid-version", "pack.json", ["version"], "1.7"),
            ("bad-id", "pack.json", ["id"], "a/b"),
            ("bad-pack-keys", "pack.json", ["script"], "unsafe"),
            ("uri", "pack.json", ["characters", 0, "portrait"], "res://icon.png"),
            ("parent", "pack.json", ["characters", 0, "presentation"], "../outside.json"),
            ("absolute", "pack.json", ["characters", 0, "fighterPath"], "C:/other.json"),
            ("unc", "pack.json", ["characters", 0, "fullBody"], r"\\host\share\body.png"),
            ("encoded", "pack.json", ["stages", 0], "%2e%2e/stage.json"),
            ("bad-music-slot", "pack.json", ["bgm", "stage:unregistered"], "audio/lab.wav"),
            ("bad-display", "pack.json", ["characters", 0, "displayName"], "a\nb"),
            ("unknown-move", "pilot/fighter.json", ["moves", 0, "arbitrary"], 1),
            ("null-move", "pilot/fighter.json", ["moves", 0], None),
            ("missing-commands", "pilot/fighter.json", ["commands"], None),
            ("controller", "pilot/fighter.json", ["moves", 0, "sourceProgram"], {}),
            ("invalid-fighter", "pilot/fighter.json", ["fighterId"], "another"),
            ("invalid-set", "pilot/presentation.json", ["fighterId"], "another"),
            ("bad-sprite-ref", "pilot/manifest.json", ["actions", 0, "frames", 0, "sprite_index"], 9),
            ("bad-flip", "pilot/manifest.json", ["actions", 0, "frames", 0, "flip"], "X"),
            ("bad-rect", "pilot/manifest.json", ["sprites", 0, "region", "w"], 2048),
            ("bad-loop", "pilot/manifest.json", ["actions", 0, "loop_start"], 400),
            ("duplicate-action", "pilot/manifest.json", ["actions", 1, "action"], 0),
            ("duplicate-sprite", "pilot/manifest.json", ["sprites", 1, "image"], 0),
            ("bad-schedule", "pilot/binding.json", ["clips", "idle"], dict(action=0, loop=False, frameSchedule=[100])),
            ("missing-phase", "pilot/binding.json", ["moves"], {}),
            ("other-audio", "pilot/binding.json", ["moveSounds", "StandLightPunch", 0, "sound"], "user://sample.wav"),
            ("other-effect", "pilot/binding.json", ["effects"], {"StandLightPunch": [
                dict(clip="idle", tick=0, sound="pack://someone/sample.wav")]}),
            ("bad-stage", "lab/stage.json", ["stage3d"], dict(scene="res://scenes/Boot.tscn")),
            ("other-stage", "lab/stage.json", ["layers", 0, "sprite"], "file:///stage.png"),
            ("bad-time", "lab/stage.json", ["layers", 1, "frames", 0, "time"], 0),
            ("bad-camera", "lab/stage.json", ["camera", "boundLeft"], 9),
            ("bad-scale", "lab/stage.json", ["worldScale"], 200),
            ("bad-spawn", "lab/stage.json", ["player", "p1StartX"], -900),
        ]
        for name, file, keys, value in cases:
            mutate(self.install(name), file, keys, value)
        out = self.boot("--check-packs", status=1)
        self.assertIn(f"packs=1 rejected={len(cases)} fighters={self.builtins+1} stages={self.stages+1}", out)
        for name, *_ in cases:
            self.assertIn(f"rejected {name}:", out)
        self.assertIn("accepted id=signal-demo", out)

    def test_declarative_geometry_and_stage_without_music(self):
        directory = self.install()
        manifest = load(directory / "pack.json")
        del manifest["characters"][0]["spriteDirectory"]
        (directory / "pack.json").write_bytes(encode(manifest))
        stage = load(directory / "lab/stage.json")
        del stage["bgm"]
        (directory / "lab/stage.json").write_bytes(encode(stage))
        for name in ("pilot/manifest.json", "pilot/binding.json", "pilot/atlas-000.png",
                     "audio/sample.wav", "audio/lab.wav"):
            (directory / name).unlink()
        seal(directory)
        out = self.boot("--ui-auto-start=training", *tap(98, "A"), "--ui-auto-stage=signal-lab", "--ui-quit-frame=650")
        self.assertIn("[MvpTraining] start p1=SignalPilot", out)
        self.assertIn("[Bgm] path=pack://signal-demo/audio/battle.wav loop=True", out)

    def test_root_limit_and_unsafe_audio(self):
        for i in range(65):
            (self.mods / f"slot{i}").mkdir()
        out = self.boot("--check-packs", status=1)
        self.assertIn("At most 64", out)
        self.mods.rename(self.base / "retired")
        self.mods.mkdir()
        directory = self.mods / "broken"
        directory.mkdir()
        (directory / "pack.json").write_bytes(encode(dict(schemaVersion=1, id="bad", version="0.1.0",
                                                        bgm=dict(menu="invalid.mp3"))))
        (directory / "invalid.mp3").write_bytes(b"ID3" + bytes(50))
        seal(directory)
        self.assertIn("Invalid ID3", self.boot("--check-packs", status=1))

    def test_filesystem_hash_and_media_validation(self):
        self.install("healthy")
        for kind, file, payload in (("tamper", "audio/menu.wav", b"edited"),
                                    ("script", "entry.gd", b"# inert fixture"),
                                    ("unlisted", "extra.json", b"{}"),
                                    ("case", "pilot/Fighter.json", b"{}"),
                                    ("bad-json", "pack.json", b'{"schemaVersion":'),
                                    ("duplicate", "pack.json", b'{"schemaVersion":1,"SchemaVersion":2}'),
                                    ("reserved", "CON.json", b"{}"),
                                    ("oversized", "pack.json", b" " * 262145)):
            (self.install(kind) / file).write_bytes(payload)
        for kind, file, payload in (("image", "lab/grid.png", b"wrong format"),
                                    ("wave", "audio/lab.wav", b"wrong format"),
                                    ("unused", "unused.json", b"{}")):
            directory = self.install(kind)
            (directory / file).write_bytes(payload)
            seal(directory)
        (self.install("missing") / "lab/grid.png").unlink()
        (self.mods / "link").symlink_to(self.template, target_is_directory=True)
        sample = self.install("linked-file") / "audio/menu.wav"
        sample.unlink()
        sample.symlink_to(self.template / "audio/menu.wav")
        (self.install("nested-link") / "other").symlink_to(self.template, target_is_directory=True)
        out = self.boot("--check-packs", status=1)
        for folder in self.mods.iterdir():
            if folder.name != "healthy":
                self.assertIn(f"rejected {folder.name}:", out)
        self.assertIn("SHA-256 mismatch", out)
        self.assertIn("accepted id=signal-demo", out)

    def test_conflicts_reject_every_claimant(self):
        bgm(self.mods / "one", "same", "menu")
        bgm(self.mods / "two", "SAME", "select")
        bgm(self.mods / "three", "first", "battle")
        bgm(self.mods / "four", "second", "battle")
        out = self.boot("--check-packs", status=1)
        self.assertIn("packs=0 rejected=4", out)
        self.assertEqual(2, out.count("ambiguous pack:"))
        self.assertEqual(2, out.count("ambiguous bgm:"))
        self.assertNotIn("accepted id=", out)

    def test_reserved_hidden_and_localized_names(self):
        directory = self.install()
        for file in ("pilot/fighter.json", "pilot/presentation.json"):
            mutate(directory, file, ["fighterId"], "Krizalid")
        mutate(directory, "pack.json", ["characters", 0, "fighterId"], "Krizalid")
        self.assertIn("ambiguous fighter:Krizalid", self.boot("--check-packs", status=1))
        directory.rename(self.base / "removed")
        directory = self.install()
        mutate(directory, "lab/stage.json", ["displayName"], "训练场")
        self.assertIn("ambiguous stage-name:", self.boot("--check-packs", status=1))
        mutate(directory, "lab/stage.json", ["displayName"], "Signal Studio")
        for file in ("pilot/binding.json", "pilot/presentation.json"):
            mutate(directory, file, ["visualId"], "terry98-mvp-d-default")
        mutate(directory, "pack.json", ["characters", 0, "visualId"], "terry98-mvp-d-default")
        self.assertIn("ambiguous visual:", self.boot("--check-packs", status=1))

    def test_no_mods_legacy_and_tournament(self):
        self.install()
        (self.mods / "broken").mkdir()
        for flag, policy in (("--no-mods", "disabled"), ("--ui-roster=res://data/roster.json", "disabled"),
                             ("--tournament", "tournament")):
            out = self.boot(flag, frames=150)
            self.assertIn(f"policy={policy} packs=0 fighters={self.builtins} stages={self.stages}", out)
            self.assertNotIn("signal-demo", out)
            self.assertNotIn("rejected", out)
            self.assertIn("[Bgm] path=res://data/audio/bgm/menu.mp3", out)
        for option in ("--p1-fighter-file=outside.json", "--ui-roster=res://data/roster.json",
                       "--ui-auto-start=training", "--check-packs"):
            out = self.boot("--tournament", option, status=2, frames=150)
            self.assertIn("refusing startup", out)

    def test_tournament_disallows_legacy_diagnostics_before_separator(self):
        self.install()
        for early in (("--check-packs",), ("--bindings-selftest",), ("--ui-all-stage-fixtures", "--ui-e5=walls")):
            out = self.boot("--tournament", engine_args=early, status=2, frames=100)
            self.assertIn("refusing startup", out)
            self.assertNotIn("[BindingsSelfTest]", out)
            self.assertNotIn("signal-demo", out)

    @unittest.skipUnless(GAME, "Requires a staged release")
    def test_executable_sibling_and_cross_root_conflict(self):
        package = self.base / "release"
        exe = Path(GAME).resolve()
        shutil.copytree(exe.parent, package, ignore=shutil.ignore_patterns("mods"))
        shutil.copytree(self.template, package / "mods/first")
        self.assertIn("accepted id=signal-demo", self.boot("--check-packs", exe=package / exe.name))
        self.install("second")
        out = self.boot("--check-packs", exe=package / exe.name, status=1)
        self.assertIn("packs=0 rejected=2", out)

    @unittest.skipUnless(LOCKED, "Requires a locked export")
    def test_compiled_tournament_requires_no_switch(self):
        self.install()
        out = self.boot(exe=LOCKED, frames=150)
        self.assertIn("policy=tournament packs=0", out)
        self.assertNotIn("signal-demo", out)
        self.assertIn("refusing startup", self.boot("--ui-roster=custom.json", exe=LOCKED, status=2, frames=90))
