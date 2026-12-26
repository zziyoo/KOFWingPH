"""Join external life-boundary observations to the actual C# calculation."""
import json
from pathlib import Path
import struct
import sys

OUT = Path(__file__).resolve().parents[2] / "docs/r19-root-throw-live"


def check(export):
    if not __debug__:
        raise ValueError("Assertions required")
    data = [json.loads(row) for row in (OUT / "native/observed.jsonl").read_bytes().splitlines()]
    columns = data[0]["paidColumns"]
    probe = {int(row["key"]): dict(zip(columns,row["paid"],strict=True))
             for row in data[1:] if row["kind"]=="sweep"}
    candidates = json.loads((export / "payments.json").read_bytes())
    assert len(probe)==len(candidates)==16 and set(probe)=={c["Before"] for c in candidates}
    for c in candidates:
        native=probe[c["Before"]]
        assert native["t"]==c["Frame"] and native["request"]==c["Request"]
        assert native["debit"]==c["Damage"] and native["after"]==c["Before"]-c["Damage"]
        # System.Text.Json prints the shortest float32 round trip.
        assert struct.pack("<f",native["finalDefense"])==struct.pack("<f",c["Defense"])
    (OUT / "payments.json").write_bytes((json.dumps(candidates,indent=2)+"\n").encode())
    print("16/16 matching request, defense, debit and resulting life")


if __name__=="__main__":
    check(Path(sys.argv[1]))
