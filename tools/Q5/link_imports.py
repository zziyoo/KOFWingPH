"""Link only existing ignored imports for the P probes. No editor scan, source replacement or cache clone."""
from pathlib import Path
import hashlib
import os
import re
import shutil
import sys

ROOT = Path(__file__).resolve().parents[2]
SOURCE = Path(sys.argv[1]).resolve()
if ROOT.drive != SOURCE.drive or shutil.disk_usage(ROOT).free < 3 * 1024**3:
    raise RuntimeError("Expected same drive and 3 GiB free")


def digest(p):
    with p.open("rb") as f:
        return hashlib.file_digest(f, "md5").hexdigest()


def link(src):
    relative = src.relative_to(SOURCE)
    dest = ROOT / relative
    if dest.exists():
        if not src.samefile(dest) and digest(src) != digest(dest):
            raise ValueError(f"Different resource at {relative}")
        return
    if relative.parts[:2] not in ((".godot", "imported"), ("data", "characters")):
        raise ValueError(f"Expected existing tracked asset {relative}")
    dest.parent.mkdir(parents=True, exist_ok=True)
    os.link(src, dest)


count = 0
for remap in [SOURCE / "icon.svg.import", *sorted((SOURCE / "data").rglob("*.import"))]:
    if "third-heights" in remap.as_posix():
        continue
    source = remap.with_suffix("")
    contents = remap.read_text(encoding="utf8")
    paths = re.findall(r'^path(?:\.\w+)?="res://(\.godot/imported/[^/"]+)"', contents, re.M)
    if len(paths) != 1:
        raise ValueError(f"Expected a single Compatibility import for {remap}")
    asset = SOURCE / paths[0]
    checks = asset.with_suffix(".md5").read_text()
    if f'dest_md5="{digest(asset)}"' not in checks or f'source_md5="{digest(source)}"' not in checks:
        raise ValueError(f"Stale cache for {remap}")
    for src in (source, remap, asset):
        link(src)
    count += 1
print(f"Verified {count} cached imports")
