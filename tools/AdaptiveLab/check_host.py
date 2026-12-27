"""Read-only integration check after Debug Godot and Release AdaptiveLab builds.

Run in the candidate checkout and again in the intended integration checkout.
This checks the built dependency boundaries and rule digest, not player data or
a particular model. The game loader must still verify the local fighter/config.
"""
import hashlib
import json
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
BATTLE = ROOT / "core/BattleCore"
GAME = ROOT / ".godot/mono/temp/bin/Debug"
LAB = ROOT / "tools/AdaptiveLab/bin/Release/net8.0"


def require(ok, message):
    if not ok:
        raise SystemExit(message)


def source_digest():
    # FingerprintBattleSources in Adaptive.csproj uses normalized relative names,
    # CRLF -> LF and BitConverter's hyphen-separated uppercase byte encoding.
    paths = [p for p in BATTLE.rglob("*.cs") if p.relative_to(BATTLE).parts[0] not in ("bin", "obj")]
    paths.append(BATTLE / "BattleCore.csproj")
    manifest = hashlib.sha256()
    for path in sorted(paths, key=lambda p: p.as_posix()):
        name = "../" + path.relative_to(ROOT / "core").as_posix()
        content = path.read_bytes().decode("utf-8-sig").replace("\r\n", "\n")
        digest = hashlib.sha256(content.encode()).digest().hex("-").upper()
        manifest.update(f"{name}:{digest}\n".encode())
    return manifest.hexdigest().upper()


def check_host(directory, name, config, digest):
    manifest = json.loads((directory / f"{name}.deps.json").read_text(encoding="utf-8-sig"))
    target = manifest["targets"][manifest["runtimeTarget"]["name"]]
    graph = {module.split("/")[0]: set(entry.get("dependencies", {})) for module, entry in target.items()}
    require("NewKOF.Adaptive" in graph[name], f"{name} must use the shared inference library")
    require("NewKOF.BattleCore" in graph["NewKOF.Adaptive"], "Missing BattleCore dependency")
    require((directory / f"{name}.dll").is_file(), f"Missing {name} binary")
    if directory == GAME:
        require("AdaptiveLab" not in graph, "Game depends on offline training")
        for path in directory.rglob("*"):
            require(path.stem != "AdaptiveLab" and path.suffix.lower() not in (".nkai", ".nklog", ".nkreplay"),
                    "Unexpected trainer, model, recording or replay in the game output")
    else:
        require(not {"NewKOF", "GodotSharp", "GodotSharpEditor"} & graph.keys(), "Headless lab depends on game")

    for library in ("Adaptive", "BattleCore"):
        dll = f"NewKOF.{library}.dll"
        built = ROOT / "core" / library / "bin" / config / "net8.0" / dll
        require((directory / dll).read_bytes() == built.read_bytes(), f"Stale {dll} in {name}")
    generated = ROOT / "core/Adaptive/obj" / config / "net8.0/RulesDigest.g.cs"
    require(f'"{digest}"' in generated.read_text(encoding="utf-8-sig"),
            f"{config} fingerprint differs from BattleCore sources. Rebuild both hosts.")


if __name__ == "__main__":
    expected = source_digest()
    check_host(GAME, "NewKOF", "Debug", expected)
    check_host(LAB, "AdaptiveLab", "Release", expected)
    print("Verified Godot and lab build boundaries. BattleCore source digest", expected)
