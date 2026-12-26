"""Reduce local BattleSession exports to numeric traces, never import a character."""
from pathlib import Path
import hashlib
import json
import sys

ROOT = Path(__file__).resolve().parents[2]
F2 = ROOT / "docs/r19-root-throw-1500"
OUT = ROOT / "docs/r19-root-throw-live"
NAMES = ("repeat", "lethal", "ko", "hit", "shift", "guard", "whiff")
FILES = {"repeat0": "repeat", "ko1": "low", "lethal0": "lethal"}


def verify(folder):
    if not __debug__:
        raise ValueError("Run with assertions enabled")
    report = {"base": "e9a42a676b6d880361762d7815758580ab3eb172",
              "columns": ("key frame issuerX receiverX receiverHeight issuerState issuerTime "
                          "receiverState receiverTime library pending boundTo pause queued life "
                          "target eventNames checkpointSHA256").split(), "cases": {}}
    cases = json.loads((F2 / "receipt.json").read_bytes())["cases"]
    lines = []
    for name in NAMES:
        for seat in (0, 1):
            key = name + str(seat)
            local = FILES.get(key,key)
            raw = (folder / (local+".jsonl")).read_bytes()
            if key in FILES:
                summary = json.loads((OUT / f"reel/{local}.json").read_bytes())
                assert hashlib.sha256(raw).hexdigest() == summary["sourceSHA256"]
            steps = [json.loads(line) for line in raw.splitlines()]
            hashes = (folder / (key+".sha256")).read_text(encoding="utf-8").splitlines()
            assert len(steps)==len(hashes) and all(len(bytes.fromhex(h))==32 for h in hashes)
            ends = [r for r in map(json.loads, (F2 / (key+".jsonl")).read_bytes().splitlines()) if r[1]=="end"]
            def frames(event):
                return [r["frame"] for r in steps if event in r["events"]]
            starts = cases[key]["acquire"]
            assert frames("ThrowHit")==starts and frames("ThrowDamage")==cases[key]["paid"]
            assert frames("ThrowRelease")==[s+(212 if name=="lethal" else 251) for s in starts]
            assert frames("Knockout")==([306] if name=="lethal" else [])
            paid, compared, freezes = [], 0, 0
            for t, row in enumerate(steps):
                assert row["frame"]==t
                a,b = row["fighters"][seat],row["fighters"][1-seat]
                if row["payment"] is not None:
                    paid.append(row["payment"])
                    assert paid[-1]["Request"]==-221 and paid[-1]["Before"]-paid[-1]["Damage"]==b["life"]
                if row["pause"]:
                    freezes+=1
                    assert row["fighters"]==steps[t-1]["fighters"]
                if any(s<=t<s+(213 if name=="lethal" else 278) for s in starts) and 2*t+1<len(ends):
                    na,nb=ends[2*t+seat],ends[2*t+1-seat]
                    compared+=1
                    for root,ref in [(a,na),(b,nb)]:
                        assert [root["state"],root["library"],root["time"]]==ref[4:7], (key,t)
                        assert abs(root["x"]-ref[11])<=.0001 and abs(root["y"]-max(0,-ref[12]))<=.0001
                        assert root["life"]==ref[10] and root["pending"]==ref[18]
                        assert root["facing"]==ref[13] and row["gameTime"]==ref[28][1]
                    assert row["pause"]==nb[22] and (b["boundTo"]==seat)==(nb[14]!=-1)
                    assert (a["target"]==1-seat)==bool(na[16])==bool(nb[26])
                line = [key,t,a["x"],b["x"],b["y"],a["state"],a["time"],b["state"],b["time"],
                        b["library"],b["pending"],b["boundTo"],row["pause"],row["nextPause"],
                        b["life"],a["target"],row["events"],hashes[t]]
                lines.append(json.dumps(line,separators=(",",":")))
            report["cases"][key] = dict(frames=len(steps),comparedInWindow=compared,
                frozen=freezes,acquired=starts,paid=paid,released=frames("ThrowRelease"),
                terminal=steps[-1]["outcome"])
    payload=("\n".join(lines)+"\n").encode()
    report.update(traceSHA256=hashlib.sha256(payload).hexdigest(),restoredFrames=len(lines),
                  comparedFrames=sum(c["comparedInWindow"] for c in report["cases"].values()))
    (OUT / "live.jsonl").write_bytes(payload)
    (OUT / "live.json").write_bytes((json.dumps(report,indent=2)+"\n").encode())
    print(len(report["cases"]),len(lines),report["comparedFrames"])


if __name__ == "__main__":
    verify(Path(sys.argv[1]))
