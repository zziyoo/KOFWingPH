"""Linux developer acceptance launcher. Uses only tracked game inputs and generated silence.
Requires Python 3.11+, Git, .NET SDK 8, ffmpeg and Godot 4.7.2 .NET.
No production packages or player profiles are installed, modified or certified.
"""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import wave

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
from check_windows_package import require_tournament_feature
from check_windows_super_sparks import read_directory
from verify_tournament import DATA, MARKER, inventory


def prepare(project):
    # Use the working copies of tracked files only. A developer's private imports and
    # installed packs are not part of this test. Do not even open tracked audio blobs.
    inputs = ("scripts", "scenes", "data", "core/BattleCore", "icon.svg", "icon.svg.import",
              "NewKOF.csproj", "NewKOF.sln", "project.godot", "export_presets.cfg",
              "THIRD_PARTY_NOTICES.txt", "mods/.gdignore")
    files = subprocess.check_output(["git", "ls-files", "-z", "--", *inputs], cwd=ROOT)
    wav = project.parent / "silence.wav"
    with wave.open(str(wav), "wb") as audio:
        audio.setparams((1, 2, 16000, 0, "NONE", "silence"))
        audio.writeframes(bytes(32000))
    mp3 = wav.with_suffix(".mp3")
    subprocess.run(["ffmpeg", "-loglevel", "error", "-i", wav, "-c:a", "libmp3lame", mp3], check=True, timeout=20)
    for name in files.decode("utf-8").split("\0"):
        if not name:
            continue
        target = project / name
        target.parent.mkdir(parents=True, exist_ok=True)
        src = {".wav": wav, ".mp3": mp3}.get(target.suffix.lower(), ROOT / name)
        shutil.copyfile(src, target)
    fixture = project / "mods/must-not-ship/pack.json"
    fixture.parent.mkdir(parents=True)
    fixture.write_text('{"fixture": true}', encoding="utf-8")
    # Temporary presets mirror the two Windows policies for Linux execution.
    preset = project / "export_presets.cfg"
    windows = preset.read_text(encoding="utf-8")
    linux = windows.replace("preset.0", "preset.2").replace("preset.1", "preset.3")
    linux = linux.replace("Windows Desktop", "Linux").replace("Windows Tournament", "Linux Tournament")
    linux = linux.replace("NewKOF.exe", "NewKOF.x86_64")
    preset.write_text(windows + "\n" + linux, encoding="utf-8")


def check_windows(folder, locked):
    binaries = inventory(folder)
    blob = (folder / "NewKOF.pck").read_bytes()
    directory = read_directory(blob)
    if any(key.startswith(("mods/", "core/", "build/", "tests/")) for key in directory):
        raise RuntimeError("Unexpected development files in export")
    if locked and any("MugenPreview" in key for key in directory):
        raise RuntimeError("Unexpected preview tool in event export")
    start, size, *_ = directory["project.binary"]
    try:
        require_tournament_feature(blob[start:start + size])
        feature = True
    except ValueError:
        feature = False
    marker = MARKER in (folder / DATA / "NewKOF.dll").read_bytes()
    if feature != locked or marker != locked:
        raise RuntimeError("Unexpected PCK feature or assembly policy")
    print(f"Windows smoke only, locked={locked}, PCK entries={len(directory)}, files={len(binaries)}", flush=True)


def run(godot, release, windows):
    with tempfile.TemporaryDirectory(prefix="newkof-smoke-") as temp:
        folder = Path(temp)
        project = folder / "game"
        prepare(project)
        env = dict(os.environ, XDG_CONFIG_HOME=str(folder / "config"), XDG_CACHE_HOME=str(folder / "cache"),
                   NewKofTournamentBuild="false")
        for key in ("NEWKOF_GAME", "NEWKOF_TOURNAMENT"):
            env.pop(key, None)
        engine = [godot, "--headless", "--path", str(project)]
        subprocess.run(["dotnet", "build", "NewKOF.csproj"], cwd=project, env=env, check=True, timeout=300)
        subprocess.run([*engine, "--import"], cwd=project, env=env, check=True, timeout=300)
        for platform in (["Linux"] if release else []) + (["Windows"] if windows else []):
            for locked in (False, True):
                preset = platform + (" Tournament" if locked else " Desktop" if platform == "Windows" else "")
                package = folder / preset
                package.mkdir()
                exe = package / ("NewKOF.exe" if platform == "Windows" else "NewKOF.x86_64")
                subprocess.run([*engine, "--export-release", preset, exe, "--quit"], cwd=project, check=True,
                               env=dict(env, NewKofTournamentBuild=str(locked).lower()), timeout=480)
                if platform == "Windows":
                    check_windows(package, locked)
                else:
                    env["NEWKOF_TOURNAMENT" if locked else "NEWKOF_GAME"] = str(exe)
        env.update(NEWKOF_GODOT=godot, NEWKOF_PROJECT=str(project))
        subprocess.run([sys.executable, "-m", "unittest", "discover", "-s", "tests/ExternalResources", "-v"],
                       env=env, cwd=ROOT, check=True, timeout=900)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("godot", help="Path to Godot 4.7.2 .NET")
    parser.add_argument("--release", action="store_true", help="Run the Linux exports instead of the editor build")
    parser.add_argument("--windows", action="store_true", help="Also inspect both cross-exported Windows packages")
    options = parser.parse_args()
    executable = shutil.which(options.godot)
    if not executable or not sys.platform.startswith("linux"):
        parser.error("Provide a Linux Godot .NET executable")
    run(str(Path(executable).resolve()), options.release, options.windows)
