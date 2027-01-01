"""Create a data-only starter pack or refresh the SHA-256 file list after editing.
Run the game with -- --check-packs for full validation by the real game loaders.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import stat
import struct
import tempfile
import wave
import zlib

ROOT = Path(__file__).resolve().parents[1]
COMPONENT = re.compile(r"[A-Za-z0-9][A-Za-z0-9._-]{0,95}")
DEVICES = re.compile(r"(?:CON|PRN|AUX|NUL|(?:COM|LPT)[0-9])", re.I)
EXTENSIONS = {".json", ".png", ".mp3", ".wav"}


def valid_name(name):
    return (COMPONENT.fullmatch(name) and ".." not in name and not name.endswith(".")
            and not DEVICES.fullmatch(name.split(".")[0]))


def identifier(name):
    if len(name) > 80 or "." in name or not valid_name(name):
        raise ValueError(f"Invalid identifier: {name}")
    return name


def create(directory):
    directory = directory.absolute()
    if not valid_name(directory.name):
        raise ValueError(f"Invalid pack directory: {directory.name}")
    for parent in reversed(directory.parents):
        if parent.exists() or parent.is_symlink():
            check_path(parent)
    directory.mkdir(parents=True, exist_ok=False)


def check_path(path):
    info = path.lstat()
    if (stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT
            or not (stat.S_ISREG(info.st_mode) or stat.S_ISDIR(info.st_mode))):
        raise ValueError(f"Expected regular file or directory: {path}")


def unique(rows):
    obj = {}
    keys = set()
    for key, value in rows:
        if key.casefold() in keys:
            raise ValueError(f"Duplicate key: {key}")
        keys.add(key.casefold())
        obj[key] = value
    return obj


def encode(value):
    return (json.dumps(value, ensure_ascii=False, allow_nan=False, indent=2) + "\n").encode()


def seal(directory):
    """Write only pack.json via atomic replacement. Never follow asset symlinks."""
    directory = directory.absolute()
    for parent in [*reversed(directory.parents), directory]:
        check_path(parent)
    manifest = directory / "pack.json"
    check_path(manifest)
    if manifest.stat().st_size > 256 * 1024:
        raise ValueError("pack.json too large")
    data = json.loads(manifest.read_text(encoding="utf-8-sig"), object_pairs_hook=unique)
    if not isinstance(data, dict) or type(data.get("schemaVersion")) is not int or data["schemaVersion"] != 1:
        raise ValueError("Expected pack schemaVersion 1")
    files = {}
    if not valid_name(directory.name):
        raise ValueError("Invalid pack directory")
    total = 0
    count = 0
    json_bytes = 0

    def scan(folder, depth):
        nonlocal total, count, json_bytes
        if depth > 6:
            raise ValueError("Too many subdirectories")
        seen = set()
        for file in sorted(folder.iterdir()):
            name = file.name
            key = file.relative_to(directory).as_posix()
            check_path(file)
            count += 1
            if not valid_name(name) or len(key) > 180 or name.casefold() in seen or count > 576:
                raise ValueError(f"Invalid or ambiguous entry: {key}")
            seen.add(name.casefold())
            if file.is_dir():
                scan(file, depth + 1)
            elif file != manifest:
                size = file.stat().st_size
                total += size
                if file.suffix == ".json":
                    json_bytes += size
                if (file.suffix not in EXTENSIONS or not 0 < size <= 64 * 1024**2
                        or file.suffix == ".png" and size > 32 * 1024**2 or json_bytes > 16 * 1024**2
                        or total > 192 * 1024**2 or len(files) >= 512):
                    raise ValueError(f"Unsupported file or size limit: {key}")
                with file.open("rb") as stream:
                    files[key] = hashlib.file_digest(stream, "sha256").hexdigest()

    scan(directory, 0)
    if not files:
        raise ValueError("No pack data files")
    data["files"] = files
    payload = encode(data)
    if len(payload) > 256 * 1024 or total + len(payload) > 192 * 1024**2:
        raise ValueError("Pack or manifest too large")
    with tempfile.NamedTemporaryFile(dir=directory, delete=False) as output:
        output.write(payload)
    try:
        os.replace(output.name, manifest)
    finally:
        Path(output.name).unlink(missing_ok=True)
    return hashlib.sha256(payload).hexdigest()


def png(file, width, height, pixel):
    """Generate the original geometric test art using only the standard library."""
    def chunk(kind, data):
        return (struct.pack(">I", len(data)) + kind + data
                + struct.pack(">I", zlib.crc32(kind + data)))

    rows = bytearray()
    for y in range(height):
        rows.append(0)
        for x in range(width):
            rows.extend(pixel(x, y))
    file.write_bytes(b"\x89PNG\r\n\x1a\n"
                     + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
                     + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b""))


def example(directory):
    """One selectable original robot with a converted-format binding and a 2D training/versus stage."""
    create(directory)
    for name in ("pilot", "lab", "audio"):
        (directory / name).mkdir()
    source = ROOT / "docs/examples/R17EditorExample.fighter.json"
    fighter = json.loads(source.read_text(encoding="utf-8"))
    fighter.update(fighterId="SignalPilot", displayName="PILOT")
    moves = [move["moveId"] for move in fighter["moves"]]
    (directory / "pilot/fighter.json").write_bytes(encode(fighter))
    presentation = dict(schemaVersion=1, fighterId="SignalPilot", visualId="signal-pilot",
                        animations=[dict(name="idle", loop=True, framesPerStep=1,
                                         frames=[dict(width=30, height=80, offsetX=0, offsetY=0,
                                                      rotation=0, color="#48DECD")])],
                        states={"Standing": "idle"})
    (directory / "pilot/presentation.json").write_bytes(encode(presentation))

    def pilot(x, y):
        pose, x = divmod(x, 96)
        if pose == 1 and 41 <= y < 52 and 48 <= x < 92:
            return (252, 191, 82, 255)
        if 28 <= x <= 66 and 12 <= y < 37:
            return (14, 43, 65, 255) if 20 <= y < 27 and x > 42 else (110, 234, 222, 255)
        if 30 <= x <= 62 and 39 <= y < 68:
            return (245, 196, 77, 255) if y < 45 else (13, 130, 160, 255)
        if 68 <= y < 94 and (25 <= x < 40 or 53 <= x < 68):
            return (72, 222, 205, 255)
        return (0, 0, 0, 0)

    png(directory / "pilot/atlas-000.png", 192, 96, pilot)
    png(directory / "pilot/body.png", 96, 96, pilot)
    png(directory / "pilot/portrait.png", 50, 50, lambda x, y: pilot(x + 22, y + 3))
    sprites = [dict(group=0, image=i, origin_x=48, origin_y=94, region=dict(page=0, x=i*96, y=0, w=96, h=96))
               for i in range(2)]
    actions = [dict(action=i, loop_start=None,
                    frames=[dict(group=0, image=i, sprite_index=i, x=0, y=0, time=6, flip="")])
               for i in range(2)]
    (directory / "pilot/manifest.json").write_bytes(encode(dict(localcoord=320, sprites=sprites, actions=actions)))
    clips = {"idle": 0, "strike": 1}
    for move in fighter["moves"]:
        for projectile in move.get("projectiles", []):
            clips["projectile_" + projectile["projectileTypeId"]] = 0
    binding = dict(schemaVersion=2, visualId="signal-pilot", fallback="idle", clips=clips,
                   moves={mid: dict(Startup="idle", Active="strike", Recovery="idle") for mid in moves},
                   moveSounds={"StandLightPunch": [dict(tick=0, sound="audio/sample.wav")]})
    (directory / "pilot/binding.json").write_bytes(encode(binding))

    def lab(x, y):
        if y in (179, 180):
            return (110, 234, 222, 255)
        if x % 40 == 0 or y % 40 == 20:
            return (41, 74, 98, 255)
        return (21, 31 + y // 10, 61 + y // 8, 255)

    png(directory / "lab/grid.png", 800, 260, lab)
    png(directory / "lab/thumb.png", 320, 180, lambda x, y: lab(x + 240, y + 30))
    for i in range(2):
        png(directory / f"lab/lamp{i}.png", 12, 12, lambda x, y: (56 + 184*i, 200, 192, 255))
    base = dict(layer=0, delta=[1, 1], tile=[0, 0], tileSpacing=[0, 0], trans="none", alpha=[256, 0])
    stage = dict(schemaVersion=1, stageId="signal-lab", displayName="Signal Lab", category="competitive",
                 training=True, author="NewKOF example", localCoord=[320, 240], worldScale=1, zOffset=180,
                 thumbnail="lab/thumb.png", bgm="audio/lab.wav",
                 camera=dict(startX=0, startY=0, boundLeft=-160, boundRight=160, boundHigh=-80,
                             boundLow=0, verticalFollow=0.2, floorTension=0, tension=50),
                 player=dict(p1StartX=-70, p2StartX=70), playBounds=dict(left=-320, right=320),
                 layers=[dict(base, name="Grid", type="normal", start=[-400, 0], sprite="lab/grid.png"),
                         dict(base, name="Lamp", type="anim", start=[-6, 55],
                              frames=[dict(sprite=f"lab/lamp{i}.png", x=0, y=0, time=24, flip=0) for i in range(2)])])
    (directory / "lab/stage.json").write_bytes(encode(stage))
    for name in ("lab", "menu", "select", "battle", "sample"):
        with wave.open(str(directory / f"audio/{name}.wav"), "wb") as audio:
            audio.setparams((1, 2, 16000, 0, "NONE", "silence"))
            audio.writeframes(bytes(3200 if name == "sample" else 32000))
    character = dict(fighterId="SignalPilot", displayName="PILOT", displayNameZh="信标", subtitle="Signal",
                     subtitleZh="信标实验室", mode="MOD", fighterPath="pilot/fighter.json", visualId="signal-pilot",
                     presentation="pilot/presentation.json", spriteDirectory="pilot", portrait="pilot/portrait.png",
                     fullBody="pilot/body.png")
    manifest = dict(schemaVersion=1, id="signal-demo", version="1.0.0", characters=[character],
                    stages=["lab/stage.json"], bgm={key: f"audio/{key}.wav" for key in ("menu", "select", "battle")})
    (directory / "pack.json").write_bytes(encode(manifest))
    return seal(directory)


def music(directory, slot, source):
    """Create a single-slot pack by copying an authorized local file."""
    check_path(source)
    suffix = source.suffix.lower()
    if not source.is_file() or suffix not in (".mp3", ".wav") or not 0 < source.stat().st_size <= 64 * 1024**2:
        raise ValueError("Expected a local MP3 or PCM WAV up to 64 MiB")
    if slot not in {"menu", "select", "battle"}:
        stages = {json.loads(file.read_text(encoding="utf-8-sig"))["stageId"]
                  for file in (ROOT / "data/stages").glob("*.json")}
        if not slot.startswith("stage:") or slot[6:] not in stages:
            raise ValueError("Expected menu, select, battle or stage:<builtin-id>")
    manifest = dict(schemaVersion=1, id=identifier(directory.name), version="1.0.0", bgm={slot: "track" + suffix})
    create(directory)
    shutil.copyfile(source, directory / ("track" + suffix))
    (directory / "pack.json").write_bytes(encode(manifest))
    return seal(directory)


def variant(directory, base, fighter_id, name):
    """Fork a built-in combat document under a fresh ID, without copying art or audio."""
    roster = json.loads((ROOT / "data/roster.json").read_text(encoding="utf-8-sig"))["characters"]
    origin = next((entry for entry in roster if entry["fighterId"] == base and not entry.get("hidden")), None)
    if not origin or any(entry["fighterId"].casefold() == fighter_id.casefold() for entry in roster):
        raise ValueError("Use a visible built-in base and a new fighter ID")
    if not name or len(name) > 32 or name != name.strip() or not name.isprintable():
        raise ValueError("Invalid display name")
    source = ROOT / origin["fighterPath"].removeprefix("res://")
    fighter = json.loads(source.read_text(encoding="utf-8-sig"))
    fighter.update(fighterId=identifier(fighter_id), displayName=name)
    row = dict(fighterId=fighter_id, displayName=name, fighterPath="fighter.json", useVisualsFrom=base)
    manifest = dict(schemaVersion=1, id=identifier(directory.name), version="1.0.0", characters=[row])
    create(directory)
    (directory / "fighter.json").write_bytes(encode(fighter))
    (directory / "pack.json").write_bytes(encode(manifest))
    return seal(directory)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    subcommands = parser.add_subparsers(dest="action", required=True)
    for action, description in (("example", "Create original test art and silent audio"),
                                ("seal", "Refresh the hash list after editing"),
                                ("music", "Create a single music slot from a local file"),
                                ("variant", "Copy built-in fighter data under a new ID")):
        command = subcommands.add_parser(action, help=description)
        command.add_argument("directory", type=Path)
        if action == "music":
            command.add_argument("slot", help="menu, select, battle or stage:<builtin-id>")
            command.add_argument("source", type=Path)
        if action == "variant":
            command.add_argument("base", help="Built-in fighterId in data/roster.json")
            command.add_argument("fighter_id", help="Unique new fighterId")
            command.add_argument("name", help="Display name")
    options = vars(parser.parse_args())
    action = options.pop("action")
    try:
        digest = {"example": example, "seal": seal, "variant": variant, "music": music}[action](**options)
    except (OSError, ValueError, TypeError, KeyError) as error:
        parser.error(str(error))
    print(f"pack.json sha256={digest}")
