"""Collect just the numeric root route. This is not a character compiler."""
import json
from pathlib import Path
import sys
import zipfile

from native import CASE, HERE, sha

sys.path.insert(0, str(HERE.parent / "MugenImporter"))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir


def derive(archive):
    if sha(archive.read_bytes()) != CASE["archiveSha256"]:
        raise ValueError("wrong archive")
    with zipfile.ZipFile(archive) as z:
        definition, = (n for n in z.namelist() if n.lower().endswith(".def")
                       and sha(z.read(n)) == CASE["definitionSha256"])
    source, air, missing, _ = archive_inputs(archive, Path(definition).name)
    ir = build_ir(source, air)
    if missing:
        raise ValueError("incomplete source")

    def controller(number, kind, *conditions):
        state, = (s for s in ir["states"] if s["number"] == number)
        body, = (c["entries"] for c in state["controllers"] if c["type"] == kind)
        gates = [(k, v) for k, v in body if k.startswith("trigger")]
        if gates != list(conditions) or len(set(k for k, _ in body if not k.startswith("trigger"))) != len(body)-len(gates):
            raise ValueError(f"unexpected {number} {kind}")
        return dict(body)

    hit = controller(1500, "hitdef", ("triggerall", "!(P2StateNo = [130,155])"), ("trigger1", "AnimElem = 19"))
    issuer, hold = int(hit["p1stateno"]), int(hit["p2stateno"])
    if (hit["attr"], hit["id"], hit.get("p2getp1state", "1")) != ("S,ST", "1500", "1"):
        raise ValueError("unobserved capture")
    bind = controller(issuer, "targetbind", ("trigger1", "Time = 0"))
    controller(issuer, "targetlifeadd", ("trigger1", "AnimElem = 17"))
    fall = int(controller(issuer, "targetstate", ("trigger1", "AnimElem = 29"))["value"])
    exit_state = controller(issuer, "changestate", ("trigger1", "AnimTime = 0"))
    fallback = controller(hold, "changestate", ("trigger1", f"P2StateNo != {issuer}"))
    pause = controller(fall, "pause", ("triggerall", "RoundState = 2"), ("triggerall", "Time = [0,11]"),
                       ("trigger1", "(GameTime%2)=0"))
    own = controller(fall, "selfstate", ("trigger1", "Vel Y > 0 && Pos Y >= 0"))
    if (bind["pos"], bind.get("time", "1"), pause["time"], exit_state["value"], int(fallback["value"])) != (
            "85,0", "1", "2", "0", fall):
        raise ValueError("unexpected transfer")
    action, = (a for a in ir["actions"] if a["action"] == issuer)
    durations = [f["time"] for f in action["frames"]]
    if len(durations) < 29 or min(durations) <= 0:
        raise ValueError("unbounded action")
    return dict(IssuerState=issuer, Hold=hold, LifeTime=sum(durations[:16]),
                TransferTime=sum(durations[:28]), IssuerDuration=sum(durations), Fall=fall, Self=int(own["value"]))


if __name__ == "__main__":
    route = derive(Path(sys.argv[1]))
    path = HERE.parents[1] / "docs/r19-root-throw-1500/route.json"
    path.write_bytes((json.dumps(route, indent=2)+"\n").encode())
    print(route)
