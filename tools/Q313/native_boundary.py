"""Compare the candidate borrowed-state boundary to the authorized Q271A native witness."""
import gzip
import hashlib
import json
from pathlib import Path
import sys
import zipfile

proof, results = map(Path, sys.argv[1:])
assert hashlib.sha256(proof.read_bytes()).hexdigest() == "d9601ef066c1a562ca651c04979b9bcbdc580bc103bdea93cfaa6f9c735ed536"
candidates = [json.loads(line) for line in results.read_text().splitlines() if line.startswith("{")]
assert sorted(c["AttackerSeat"] for c in candidates) == [0, 1]
with zipfile.ZipFile(proof) as archive:
    for candidate in candidates:
        seat = candidate["AttackerSeat"]
        proposal = candidate["Proposal"]
        assert proposal["ActionOwner"] == candidate["AttackerOwner"]
        assert proposal["UseAttackerLibrary"] and not proposal["KeepState"] and proposal["Facing"] == 1
        for mode in ("observer", "plain"):
            with gzip.GzipFile(fileobj=archive.open(f"paired/{mode}/zero-{seat}-68-none.gz")) as trace:
                line = next(line.decode() for line in trace if line.startswith(b"Q80 ") and b"D=231/0/" in line)
            fields = dict(part.split("=", 1) for part in line.split()[2:])
            attacker, receiver = fields["A"].split("/"), fields["D"].split("/")
            assert int(attacker[0]) == candidate["AttackerState"] == 230
            assert int(attacker[1]) == candidate["Frame"] == 8
            assert int(attacker[10]) == candidate["AttackerElement"] == 4
            assert int(receiver[0]) == proposal["State"] == 231 and int(receiver[1]) == 0
            assert fields["owners"].split("/")[2:] == ["false", "true"]
            assert (float(attacker[5]), float(receiver[5])) == ((-34, 34) if seat == 0 else (34, -34))
            print(f"{mode} seat {seat}: actual source state 230, time 8, AIR element 4, receiver 231 with borrowed state / own animation")
print("4 native contact boundary witnesses match candidate source timing and proposal; settlement not implemented.")
