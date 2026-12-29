"""Private import probe for one source TargetBind. Never registers a fighter or a move."""
from hashlib import sha256
import json
from pathlib import Path

from .combat import archive_inputs
from .expressions import parse_expression, trigger_expression
from .source_ir import build_ir, selected_state
from .source_targets import integer


ARCHIVE = "1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4"
DEFINITION = "aa3710a2f336f6dda3e04f2278f89944d5c5e315c2f5c6c4ad33a51242072490"
SOURCE = "186ecf660db993fec52ff0a89fbc57b87f5da1c3df70cc995f9c7bcaf2509588"
ENGINE = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
RECEIPT = "84f9737c77ee083235001fbcfc6d8f1b561a8040b2a950edc5172f47ab9828ce"


def _require(ok, reason):
    if not ok:
        raise ValueError(reason)


def _lower(ir):
    # The real DEF uses st and st0. Their relative order isn't certified.
    # Prove uniqueness across the entire compiler set, before any suppression.
    info = ir.get("sourceInfo", {})
    members = info.get("stateCompilerMembers", [])
    _require(members and not info.get("coordinateScopeError") and
             len(set(members)) == len(members) and
             all(s["file"] in members for s in ir["states"]), "unproved compiler scope")
    state = selected_state(ir, 1501)
    axes = {"type": "S", "movetype": "A", "physics": "S"}
    _require(state["headerAxes"] == {k: dict(origin="explicit", value=v) for k, v in axes.items()},
             "unproved issuer state axes")
    sites = [(i, row) for i, row in enumerate(state["controllers"]) if row["type"] == "targetbind"]
    _require(len(sites) == 1 and sites[0][0] == 3, "unproved binding site or order")
    ordinal, row = sites[0]
    entries = row["entries"]
    _require([k for k, _ in entries] == ["type", "trigger1", "pos"] and
             entries[0][1].lower() == "targetbind", "explicit selector, duration or extra fields")
    _require(row["semantics"] == {"persistent": "1", "ignorehitpause": "0"}, "non-default timing")
    condition = trigger_expression(entries)
    _require(row["condition"] == condition.document() and
             condition.kind == "binary" and condition.value == "=" and
             condition.args[0].kind == "symbol" and condition.args[0].value == "time" and
             condition.args[1].kind == "number" and condition.args[1].value == "0",
             "requires one exact issuer time-zero guard")
    # The general expression grammar treats a comma as a redirection.
    # TargetBind.pos has controller-specific axes, each a literal here.
    position = dict(entries)["pos"].split(",")
    _require(len(position) == 2, "requires exactly two position axes")
    x, y = (int(integer(parse_expression(axis.strip())).value) for axis in position)
    # Ikemen targetBind.Run defaults, independent of Target() read defaults.
    controller = dict(state=state["number"], ordinal=ordinal, triggerTime=int(condition.args[1].value),
                      id=-1, index=-1, time=1, x=x, y=y,
                      persistent=int(row["semantics"]["persistent"]),
                      ignoreHitPause=bool(int(row["semantics"]["ignorehitpause"])))
    return state, row, controller


def _read(path, digest):
    payload = path.read_bytes().replace(b"\r\n", b"\n")
    _require(sha256(payload).hexdigest() == digest, "unrecognized native evidence")
    return payload


def _match(rows, controller):
    _require((controller["id"], controller["index"], controller["time"]) == (-1, -1, 1) and
             controller["persistent"] == 1 and controller["ignoreHitPause"] is False,
             "unproved selector or execution defaults")
    starts = [r for r in rows if r[1] == "acquire"]
    binds = [r for r in rows if r[1] == "bind"]
    bound = [r for r in rows if r[1] == "bound"]
    ends = {(r[0], r[2]): r for r in rows if r[1] == "end"}
    _require(len(starts) == len(binds) == len(bound), "binding count differs from acquisition count")
    for start, issuer, target in zip(starts, binds, bound):
        tick, seat, source = start[0]+1, start[2], start[3]
        receiver = target[3]
        _require(seat in (0, 1) and source != receiver and
                 start[4:6] == [1500, seat] and start[27] == 1025 and
                 start[28] == [receiver, 1025, 1, 1500] and
                 issuer[:7] == [tick, "bind", seat, source, controller["state"], seat, controller["triggerTime"]] and
                 issuer[16] == [receiver] and issuer[18:23] == [False, False, False, 0, 0],
                 "not a single live issuer at initialization")
        _require(target[:7] == [tick, "bound", 1-seat, receiver, 1502, seat, 0] and
                 target[14:16] == [source, controller["time"]] and target[17] == 1500 and
                 target[18:23] == [True, False, False, 0, 0] and target[25] == 65536 and
                 target[26] == [[source, 1]] and target[28] == [source, controller["x"], controller["y"]],
                 "borrowed target, selector or operands differ")
        previous = ends[tick-1, seat]
        prior = ends[tick-1, 1-seat]
        a, b = ends[tick, seat], ends[tick, 1-seat]
        after = ends[tick+1, 1-seat]
        _require(previous[3:7] == [source, controller["state"], seat, 0] and previous[18] and
                 prior[18] and prior[14] == -1 and not b[18] and
                 all(r[3:6] == [receiver, 1502, seat] and r[17] == 1500 and r[26] == [[source, 1]]
                     for r in (prior, b, after)) and
                 a[3] == source and a[16] == [receiver] and a[13] in (-1, 1) and
                 b[14:16] == [source, 0] and after[14:16] == [-1, 0] and
                 abs(b[11]-a[11]-a[13]*controller["x"]) < .0001 and b[12]-a[12] == controller["y"],
                 "binding displacement or clearing tick differs")
    return len(binds)


def _observe(folder, controller):
    receipt = json.loads(_read(folder/"receipt.json", RECEIPT))
    _require((receipt["engine"], receipt["archive"], receipt["definition"]) ==
             (ENGINE, ARCHIVE, DEFINITION), "unexpected native source identity")
    total = 0
    for key, case in receipt["cases"].items():
        raw = _read(folder/(key+".jsonl"), case["traceSha256"])
        total += _match([json.loads(line) for line in raw.splitlines()], controller)
    _require(total == 58, "incomplete native witness")
    return dict(engine=ENGINE, receiptSha256=RECEIPT, cases=len(receipt["cases"]), observations=total)


def site_digest(body):
    return sha256(json.dumps(body, sort_keys=True, separators=(",", ":")).encode("utf-8")).hexdigest()


def compile_site(archive: Path, native: Path):
    """Only a content-pinned ZIP and matching native traces can issue the fragment."""
    _require(sha256(archive.read_bytes()).hexdigest() == ARCHIVE, "unexpected input archive")
    sources, air, missing, meta = archive_inputs(archive)
    _require(not missing and meta["zipSha256"] == ARCHIVE and meta["definitionSha256"] == DEFINITION,
             "unproven definition or missing dependency")
    state, row, controller = _lower(build_ir(sources, air))
    member = state["file"]
    _require(member == row["file"] == meta["dependencies"].get("st") and
             meta["memberSha256"][member] == SOURCE, "unexpected source member")
    evidence = _observe(native, controller)
    evidence.update(sourceMember=list(sources).index(member)+1, stateLine=state["line"], line=row["line"],
                    implicitSelector=True, implicitDuration=True)
    body = dict(format=1, kind="rootThrowTargetBind", archiveSha256=meta["zipSha256"],
                definitionSha256=meta["definitionSha256"], sourceSha256=meta["memberSha256"][member],
                controller=controller, evidence=evidence, runtimeComplete=False)
    return {**body, "siteSha256":site_digest(body)}
