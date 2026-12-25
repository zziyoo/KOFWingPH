"""Witness for the fixed historical checkout only: never publish the test atlases."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re


# Filled from the original complete historical BattleCore run, not from CI output.
EXPECTED_COUNT = 329
EXPECTED_SHA256 = "5695429c3d79d9075b31cb999a98a43da879974a861b7c1ba41f90483ff585bd"
GUID = re.compile(r"[0-9a-f]{32}")
ANSI = re.compile(r"\x1b\[[0-9;]*m")


def inventory(root):
    rows = Counter()
    for path in root.rglob("atlas-000.png"):
        parts = path.relative_to(root).parts
        mapped = ["<case>" if GUID.fullmatch(part) else part for part in parts]
        # R19F45DUnifiedTargetTests creates "original-{key}-{Guid.NewGuid():N}".
        # Retain all scenario flags; normalize only this producer's random suffix.
        if len(parts) >= 2 and parts[0] == "f45":
            mapped[1] = re.sub(r"^(original-.+)-[0-9a-f]{32}$", r"\1-<case>", mapped[1])
        relative = "/".join(mapped)
        rows[relative, hashlib.sha256(path.read_bytes()).hexdigest()] += 1
    lines = "".join(f"{n}\t{path}\t{digest}\n" for (path, digest), n in sorted(rows.items()))
    return sum(rows.values()), hashlib.sha256(lines.encode()).hexdigest()


def completed_import(text):
    clean = ANSI.sub("", text)
    return ("(Re)Importing Assets (474 steps)" in clean and
            "[ DONE ] reimport" in clean and "[ DONE ] loading_editor_layout" in clean)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--project", type=Path, required=True)
    p.add_argument("--import-log", type=Path)
    a = p.parse_args()
    count, digest = inventory(a.project/"build"/"validation")
    print(json.dumps({"count": count, "layoutAndContentHash": digest}, sort_keys=True))
    if (count, digest) != (EXPECTED_COUNT, EXPECTED_SHA256):
        raise SystemExit("historical fixture inventory differs from the full-suite reference")
    if a.import_log and not completed_import(a.import_log.read_text(errors="replace")):
        raise SystemExit("historical Godot did not complete the full 474-resource import")


if __name__ == "__main__":
    main()
