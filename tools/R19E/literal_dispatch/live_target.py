"""Verify one real precondition chain against local ZIP and native evidence. No export or installation."""
import argparse
from collections import Counter
import csv
import json
from pathlib import Path
import re
import subprocess
import sys

from native import AUDIT, HERE, PIN, ROOT, require

sys.path.insert(0, str(HERE.parent))
import global_literal_audit as ledger

d = ledger.d
LABEL = "Terry98"
ORDER = 180
TARGET = 50
DOC = ROOT / "docs/r19-global-literal-live-link/target.json"


def original(path):
    pins = d.references()
    pin = pins["standard"][LABEL]
    require(d.batch.digest(path) == pin["archiveSha256"], "archive mismatch")
    d.verify_zip(path, LABEL, pin)
    sources, air, missing, provenance = d.batch.archive_inputs(path)
    require(not missing and provenance["definitionSha256"] == pin["definitionSha256"], "source gaps")
    ir = d.build_ir(sources, air)
    require(not ir["parseIssues"] and ir["sourceInfo"]["mugenversion"] == "1.0", "source version")

    def state(n):
        row, = [s for s in ir["states"] if s["number"] == n]
        return row

    rows = state(-2)["controllers"]
    site = rows[ORDER-1]
    fields = dict(site["entries"])
    # Pin both triggerall expressions and both numbered alternatives, including
    # the private identity operands. Only the comparison result leaves memory.
    require(d.config_sha(site["condition"]) ==
            "f3f59ae4c421ebade82c080563f840f0474e222e60372fa16c42289651c4c9f6", "predicate")
    name = site["condition"]["args"][0]["args"][0]["args"][0]["args"][0]["args"][1]["value"]
    require(ledger.literal(site) == TARGET and site["line"] == 1774 and "ctrl" not in fields and
            site["semantics"] == {"persistent": "1", "ignorehitpause": "0"}, "transition")
    prefix = [(i, c["type"]) for i, c in enumerate(rows[:ORDER-1], 1)
              if c["type"] in ("changestate", "pause", "superpause")]
    require(prefix == [(13, "changestate"), (14, "changestate"), (60, "pause")], "prefix")
    suffix = state(-1)["controllers"]
    body = state(TARGET)
    require(body["line"] == 316 and "anim" not in dict(body["entries"]) and
            d.config_sha([r["entries"] for r in body["controllers"]]) ==
            "bc3ad00f4ac4d02116a957d49d807270e90034c0c2b0420fe6265620e6221546", "target body")
    axes = [body["headerAxes"][k]["value"] for k in ("type", "movetype", "physics")]
    require(axes == ["A", "I", "A"], "target header")
    actions = Counter(a["action"] for a in ir["actions"])
    coverage = {}
    for mode in d.MODES:
        policy, domain = d.policy_for(LABEL), d.domain_for(mode)
        fighter, binding, report = d.batch.compile_character(
            sources, air, policy, LABEL, LABEL.lower(), source_domain=domain)
        d.batch.apply_archive_gaps(fighter, binding, report, missing)
        require(all(pins[mode][LABEL][k] == v for k, v in d.batch.measure(report).items()), "E20 drift")
        entry, = [s for s in ledger.register(ir, report) if s["order"] == ORDER]
        require(entry["rawDefinitions"] == entry["effectiveDefinitions"] == 1 and
                entry["resolution"] == "defined-unclosed", "uniqueness")
        phases = [int(TARGET in report["phaseCoverage"][p]["root"]) for p in d.PHASES]
        gaps = [g for g in report["gaps"] if g.get("state") == TARGET]
        require(phases == [1, 0, 0, 0] and gaps[0]["file"] == body["file"] and
                gaps[0]["line"] == body["line"] and d.diagnostic(gaps[0]) == "inherited-clock" and
                not report["installedInFighter"] and not fighter["moves"], "boundary")
        coverage[mode] = dict(zip(d.PHASES, phases))
    return dict(caseId=LABEL, order=ORDER, target=TARGET, rawDefinitions=1, effectiveDefinitions=1,
                version="1.0", explicitCtrl=False, prefixStops=prefix, tailRows=len(rows)-ORDER,
                minusOneRows=len(suffix), nonliteralMinusOneChanges=sum(
                    c["type"] == "changestate" and ledger.literal(c) is None for c in suffix),
                header=axes, controllers=[c["type"] for c in body["controllers"]],
                ownAirCounts={str(i): actions[i] for i in range(41, 47)},
                firstTargetGap="inherited-clock", coverage=coverage, dispatch="blocked",
                native=observations(pin, name))


def observations(pin, required_name):
    def blob(file):
        return subprocess.check_output(["git", "show", AUDIT + ":" + file], cwd=ROOT).decode("ascii")

    evidence = "docs/r19-root-scheduling/evidence/"
    def read(key):
        return csv.DictReader(blob(evidence + key + ".csv").splitlines())

    require(json.loads(blob(evidence + "manifest.json"))["pin"] == PIN, "engine")
    source, = [r for r in read("sources") if r["case"] == "T"]
    require(source["archive"] == pin["archiveSha256"] and source["definition"] == pin["definitionSha256"]
            and source["mugen"] == "1.0", "native inputs")
    peer = blob("tools/R19E/root_schedule/fixture/peer.def")
    peer_name, = re.findall(r'(?mi)^name\s*=\s*"([^"]+)"', peer)
    require(peer_name.casefold() != required_name.strip('"').casefold(), "review changed peer identity")
    order, = [r for r in read("order") if r["case"] == "T" and r["state"] == "-2"
              and int(r["ordinal"]) == ORDER]
    require(order["site"] == "ST4@1774" and int(order["target"]) == TARGET and
            order["selected"] == order["passed"] == "0", "site mismatch")
    masks = {r["pattern"]: r["decisions"][ORDER-1] for r in read("patterns")
             if r["case"] == "T" and r["state"] == "-2"}
    frames = list(read("frames-T"))
    sample = [r for r in frames if r["rs"] == "2" and int(r["life"]) > 0 and
              all(r[k] == "0" for k in ("paused", "hp", "pause", "super", "owner", "pending")) and
              r["player"] == "1" and r["keyctrl"] == "1111" and "|-2|" in r["path"] and "|-1|" in r["path"]]
    require(sample and all([masks[m] for m in r["masks"].split("|") if m in masks] == ["N"]
                           for r in sample), "changed decision")
    return dict(audit=AUDIT, engine=PIN, peerNameMatches=False, recordedRows=len(frames),
                recordedPeerEnd820or821=sum(r["p2"] in ("820", "821") for r in frames),
                sampledRuns=len({r["run"] for r in sample}), sampledRejected=len(sample),
                includingIntros={k: int(order[k]) for k in ("passed", "failed", "skipped", "blocked", "selected")})


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--archive", type=Path, required=True)
    args = p.parse_args()
    try:
        data = json.dumps(original(args.archive), indent=2, sort_keys=True) + "\n"
        require(data == DOC.read_text(encoding="ascii"), "receipt drift")
    except Exception as exc:
        p.exit(1, f"Target evidence not verified ({type(exc).__name__}).\n")
    print("Verified one owned target. No native selection, no link.")
