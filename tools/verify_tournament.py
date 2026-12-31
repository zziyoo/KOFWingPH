"""Verify the entire Windows tournament directory against an organizer-pinned index.
Use a trusted copy of this script. Never obtain the expected digest from the candidate.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import stat

DATA = "data_NewKOF_windows_x86_64"
REQUIRED = {"NewKOF.exe", "NewKOF.pck", f"{DATA}/NewKOF.dll", f"{DATA}/NewKOF.BattleCore.dll"}
MARKER = b"NewKofTournamentLockedV1"


def regular(path):
    info = path.lstat()
    if (stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT
            or not (stat.S_ISDIR(info.st_mode) or stat.S_ISREG(info.st_mode))):
        raise ValueError(f"Unsupported entry: {path}")


def inventory(package):
    """The package contains the executable, standalone PCK and managed runtime only."""
    package = package.absolute()
    for parent in [*reversed(package.parents), package]:
        regular(parent)
    files = {}
    seen = set()
    for path in sorted(package.iterdir()):
        regular(path)
        if path.name == DATA and path.is_dir():
            candidates = sorted(path.iterdir())
        elif path.name in ("NewKOF.exe", "NewKOF.pck") and path.is_file():
            candidates = [path]
        else:
            raise ValueError(f"Unexpected package entry: {path.name}")
        for file in candidates:
            regular(file)
            name = file.relative_to(package).as_posix()
            if not file.is_file() or name.casefold() in seen:
                raise ValueError(f"Unexpected or ambiguous runtime file: {name}")
            seen.add(name.casefold())
            with file.open("rb") as stream:
                files[name] = hashlib.file_digest(stream, "sha256").hexdigest()
    if not REQUIRED.issubset(files):
        raise ValueError(f"Missing tournament files: {sorted(REQUIRED - files.keys())}")
    return files


def write_index(package, output, revision):
    """Called only after the source, PCK feature and complete official resource gate pass."""
    if not re.fullmatch(r"[0-9a-f]{40}", revision):
        raise ValueError("Missing source commit")
    if output.resolve().is_relative_to(package.resolve()):
        raise ValueError("Keep tournament index outside the package")
    files = inventory(package)
    if MARKER not in (package / DATA / "NewKOF.dll").read_bytes():
        raise ValueError("Tournament-locked assembly required")
    index = {"schemaVersion": 1, "policy": "newkof_tournament", "commit": revision, "files": files}
    raw = (json.dumps(index, sort_keys=True, indent=2) + "\n").encode("utf-8")
    with output.open("xb") as destination:
        destination.write(raw)
    return hashlib.sha256(raw).hexdigest()


def verify(package, index_file, expected):
    if not re.fullmatch(r"[0-9a-fA-F]{64}", expected):
        raise ValueError("Supply the organizer's trusted SHA-256 for the index")
    regular(index_file)
    if index_file.stat().st_size > 1024 * 1024:
        raise ValueError("Oversized index")
    raw = index_file.read_bytes()
    if hashlib.sha256(raw).hexdigest() != expected.lower():
        raise ValueError("Index does not match the organizer's SHA-256")
    index = json.loads(raw)
    if (not isinstance(index, dict) or type(index.get("schemaVersion")) is not int
            or index["schemaVersion"] != 1 or index.get("policy") != "newkof_tournament"
            or not isinstance(index.get("commit"), str) or not re.fullmatch(r"[0-9a-f]{40}", index["commit"])
            or not isinstance(index.get("files"), dict) or not all(
                isinstance(value, str) and re.fullmatch(r"[0-9a-f]{64}", value)
                for value in index["files"].values())):
        raise ValueError("Invalid tournament index")
    actual = inventory(package)
    if actual != index["files"]:
        changed = [name for name in sorted(actual.keys() | index["files"].keys())
                   if actual.get(name) != index["files"].get(name)]
        raise ValueError(f"Package mismatch: {changed}")
    return index


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package", type=Path)
    parser.add_argument("index", type=Path)
    parser.add_argument("--sha256", required=True)
    args = parser.parse_args()
    try:
        result = verify(args.package, args.index, args.sha256)
    except (ValueError, KeyError, OSError, TypeError) as exc:
        parser.error(str(exc))
    print(f"Tournament package verified. Commit {result['commit']}, {len(result['files'])} files.")
