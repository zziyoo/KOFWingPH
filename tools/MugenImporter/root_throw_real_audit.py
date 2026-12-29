"""Check the private CLI artifact and project the controller ledger without executable input."""
import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path

from mugen_importer.combat import archive_inputs
from mugen_importer.root_throw import require
from mugen_importer.root_throw_real import compile_real
from mugen_importer.source_ir import build_ir, selected_state


ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "docs/r19-root-throw-real/compiler.json"
STATES = (-1, -2, 0, 10, 11, 12, 20, 1500, 1501, 1502, 1406, 5100, 5101, 5110, 5120, 5150)

# A row may supply only a branch or operand. These labels never certify a
# controller's general semantics or every route that can reach the state.
EXTRACTED = {
    -1: (2,), -2: (*range(7, 19), 25), 0: (1,), 10: (3,), 12: (0,), 20: (3, 4),
    1500: (4, 6), 1501: (2, 3, 8, 12, 14), 1502: (2, 3), 1406: (0, 2, 6, 7, 9),
    5100: (4, 8, 14), 5101: (1, 3, 4, 5, 6), 5110: (3, 12, 13, 15), 5120: (1, 8), 5150: (4,)
}
CHECKED = {-2: (24,), 1502: (4,), 5100: (9, 13)}
HOST = {
    0: (2, 3), 20: (1, 2), 1500: (0, 1, 2, 5), 1501: (1, 13), 1502: (1,),
    5100: (6, 7), 5110: (6, 10), 5120: (3,), 5150: (6,)
}
PRESENTATION = {"explod", "playsnd", "fallenvshake", "gamemakeanim", "forcefeedback"}


def classify(state, ordinal, op, events):
    if (state, ordinal) in events:
        require(events[state, ordinal].lower() == op, "incorrect event origin")
        return "signal"
    for label, mapping in (("operand", EXTRACTED), ("guard", CHECKED), ("host", HOST)):
        if ordinal in mapping.get(state, ()):
            return label
    if state >= 5100 and op in PRESENTATION:
        return "presentationOnly"
    return "excluded"


def summarize(archive, private_output):
    image = compile_real(archive, hidden=True, root_throw_1500=True)
    canonical = (json.dumps(image, indent=2) + "\n").encode("utf-8")
    require(canonical == private_output.read_bytes(), "private image does not match conversion")
    sources, air, gaps, meta = archive_inputs(archive)
    require(not gaps and meta["zipSha256"] == image["Source"]["ArchiveSha256"], "changed input")
    ir = build_ir(sources, air)
    events = {(r["State"], r["Ordinal"]): r["Kind"] for r in image["Events"]}
    banks = []
    counts = Counter()
    for number in STATES:
        state = selected_state(ir, number)
        controls = []
        for i, row in enumerate(state["controllers"]):
            op = row["type"]
            grade = classify(number, i, op, events)
            controls.append([i, row["line"], op, grade])
            counts[grade] += 1
        banks.append(dict(state=number, member=list(sources).index(state["file"])+1,
                          line=state["line"], controllers=controls))
    require(counts["signal"] == len(events), "unresolved event")
    route = image["Route"]
    body = route["RecoveryBody"]
    links = [route[k] for k in ("Hit", "Action", "Borrowed", "Transfer", "Own")]
    links.extend(body[k] for k in ("Bounce", "Knockdown", "Rise", "Knockout"))
    links.append(route["Idle"])
    return dict(format=1, hidden=True, runtimeComplete=False, source=image["Source"],
                imageSha256=sha256(canonical).hexdigest(), imageBytes=len(canonical),
                compilerOrderCertified="stateCompilerOrder" in ir["sourceInfo"],
                selectedStates=list(STATES), parsedStates=len(ir["states"]),
                routeLinkCandidates=links,
                animationCount=len(image["Animations"]), defenseBands=len(image["Payment"]["Defense"]),
                controllerColumns=["ordinal", "line", "kind", "classification"],
                totals=dict(sorted(counts.items())), inventory=banks)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("archive", type=Path)
    cli.add_argument("private_output", type=Path)
    cli.add_argument("--write", action="store_true")
    args = cli.parse_args()
    report = summarize(args.archive, args.private_output)
    body = (json.dumps(report, indent=2) + "\n").encode("utf-8")
    if args.write:
        OUT.parent.mkdir(exist_ok=True, parents=True)
        OUT.write_bytes(body)
    else:
        require(OUT.read_bytes().replace(b"\r\n", b"\n") == body, "published inventory changed")
    print(report["imageSha256"], report["totals"])


if __name__ == "__main__":
    main()
