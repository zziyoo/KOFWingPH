"""Read five local ZIPs in memory. Emit only structural evidence, never source text."""
import argparse
from collections import Counter
import csv
import hashlib
import io
import json
from pathlib import Path
import re
import sys
from types import SimpleNamespace
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / "tools/MugenImporter"))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir, select_archive_positive_states
from mugen_importer import source_target_bind, source_transfer_graph

KEYS = ("targetstate", "targetbind", "targetlifeadd", "selfstate")
CONTEXT = {"turn", "targetfacing", "changeanim2", "pause", "superpause",
           "nothitby", "hitby", "hitoverride", "targetdrop", "hitdef", "projectile"}


def scalar(value):
    if value is None:
        return "-"
    value = value.strip()
    return str(int(value)) if re.fullmatch(r"[+-]?[0-9]{1,10}", value) else "expr"


def gate(ctrl, number):
    """Challenge the first E20 root-site guard, with only that feature enabled."""
    if ctrl["type"] == "targetstate":
        probe = source_transfer_graph.prove_root_site
        reason = "explicit bounded root/helper TargetState and paired source domain required"
        link = SimpleNamespace(transfer_runtime=True, target_bind_runtime=False)
        label = "F46-selector" if number >= 0 else "F46-global"
    elif ctrl["type"] == "targetbind":
        probe = source_target_bind.prove_root_site
        reason = "TargetBind requires explicit unique literal id/index/time/position"
        link = SimpleNamespace(target_bind_runtime=True)
        label = "F48-fields"
    else:
        return "-"
    try:
        probe(link, ctrl, number)
    except ValueError as error:
        if str(error) == reason:
            return label
        raise
    raise AssertionError("unexpected admission")


def sites(case, path, writer):
    with zipfile.ZipFile(path) as archive:
        definition, = [n for n in archive.namelist() if n.lower().endswith(".def")
                       and hashlib.sha256(archive.read(n)).hexdigest() == case["definitionSha256"]]
    src, air, missing, proof = archive_inputs(path, definition)
    if (proof["definitionSha256"] != case["definitionSha256"] or
            proof["zipSha256"] != case["archiveSha256"]):
        raise ValueError("source identity drift")
    raw = build_ir(src, air)
    ir, _ = select_archive_positive_states(raw)
    totals = Counter()
    files = list(src)
    for state in ir["states"]:
        ctrls = state["controllers"]
        context = sorted({c["type"] for c in ctrls} & CONTEXT)
        for order, c in enumerate(ctrls, 1):
            kind = c["type"]
            fields = dict(c["entries"])
            if "p2stateno" in fields:
                kind += ".p2stateno"
            elif kind not in KEYS:
                continue
            totals[kind] += 1
            if kind.endswith(".p2stateno"):
                operands = ["p2stateno", "p1stateno", "p2getp1state", "id"]
            elif kind == "targetbind":
                operands = ["time", "pos", "id", "index"]
            elif kind == "targetlifeadd":
                operands = ["value", "kill", "absolute", "id", "index"]
            elif kind == "selfstate":
                operands = ["value", "ctrl", "readplayerid"]
            else:
                operands = ["value", "id", "index"]
            def value(key):
                if key == "pos":
                    return "/".join(map(scalar, fields.get(key, "").split(","))) if key in fields else "-"
                return scalar(fields.get(key))
            if sum(k in operands for k, _ in c["entries"]) != len(set(operands) & fields.keys()):
                raise ValueError("ambiguous operands")
            writer.writerow([case["caseId"], files.index(c["file"]) + 1, c["line"],
                             state["number"], order, kind, " ".join(k+"="+value(k) for k in operands),
                             scalar(fields.get("ignorehitpause")), scalar(fields.get("persistent")),
                             int(c["condition"] is not None), " ".join(context),
                             gate(c, state["number"])])
    return dict(case=case["caseId"], states=len(ir["states"]),
                suppressed=len(raw["states"])-len(ir["states"]),
                missing=sorted(g["field"] for g in missing), counts=dict(sorted(totals.items())))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archives", nargs=5, type=Path)
    parser.add_argument("--write", action="store_true", help="refresh local evidence instead of comparing")
    args = parser.parse_args()
    pin = ROOT / "docs/r19-e20-five-case/standard-receipt.json"
    cases = json.loads(pin.read_text())["cases"]
    paths = {hashlib.sha256(p.read_bytes()).hexdigest(): p for p in args.archives}
    if set(paths) != {case["archiveSha256"] for case in cases}:
        raise ValueError("expected five distinct E20 ZIP fingerprints")
    buffer = io.StringIO()
    writer = csv.writer(buffer, lineterminator="\n")
    writer.writerow("case member line state order operation operands ignorehitpause persistent parsed state_context gate".split())
    for case in cases:
        print(json.dumps(sites(case, paths[case["archiveSha256"]], writer)))
    out = HERE / "sites.csv"
    if args.write:
        out.write_text(buffer.getvalue(), encoding="ascii", newline="")
    elif buffer.getvalue() != out.read_text(encoding="ascii"):
        raise ValueError("inventory changed")


if __name__ == "__main__":
    main()
