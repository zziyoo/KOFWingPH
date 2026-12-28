"""Generate only the frozen Q92 physical-input inventory, not native observations."""
import argparse, json, runpy
from pathlib import Path
from hashlib import sha256

DIGEST="079ce93067b32d20069b80cddd250e8e32ac6d5f2a71f1bbe77a6d6cea8eec9c"
p=argparse.ArgumentParser();p.add_argument("--out",type=Path,required=True);a=p.parse_args()
source=Path(__file__).resolve().parents[1]/"Q92/native/check.py"
assert sha256(source.read_bytes()).hexdigest()==DIGEST
rows=list(runpy.run_path(str(source))["cases"]())
assert len(rows)==194
a.out.write_text(json.dumps(rows))
