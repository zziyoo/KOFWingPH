"""Regenerate or check the isolated, numeric-only F5 source-site receipt."""
import argparse
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/MugenImporter"))
from mugen_importer.root_throw_site import compile_site


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--write", action="store_true", help="regenerate the committed numeric fragment")
    args = parser.parse_args()
    result = compile_site(args.archive, ROOT / "docs/r19-root-throw-contracts/native")
    output = ROOT / "docs/r19-root-throw-import/site.json"
    content = (json.dumps(result, indent=2) + "\n").encode("utf-8")
    if args.write:
        output.write_bytes(content)
    elif output.read_bytes().replace(b"\r\n", b"\n") != content:
        raise ValueError("source site differs from the published fragment")
    print(result["kind"], result["siteSha256"], result["evidence"]["observations"], "native bindings")


if __name__ == "__main__":
    main()
