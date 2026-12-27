"""Read the private S0 input once. Only the slot receipt may leave the machine."""
import argparse
from dataclasses import dataclass
from hashlib import sha256
from io import BytesIO
import json
from pathlib import Path
import sys
from zipfile import ZipFile

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "MugenImporter"))
from mugen_importer.combat import SourceInputs, archive_inputs, decode
from mugen_importer.root_throw import require
from mugen_importer.root_throw_site import ARCHIVE, DEFINITION, ENGINE, SOURCE
from mugen_importer.source_ir import build_ir, select_archive_positive_states, selected_state
from mugen_importer.source_text import source_lines
from mugen_importer.state200 import unique


# G3 b3b107bc, inventory.json, cases.Z. These are uncompressed *byte* hashes.
SLOTS = {
    "CMD": (9, "b7e96dd3a238b38b9af3ddfe0174b894f38209e72328968339b8636a3154a0b1"),
    "CNS": (10, SOURCE),
    "ST": (11, SOURCE),
    "ST0": (12, "1d9a290e079482c47c2e9a60fe3c6db9f3efbeaec9138aa63e9e44f75e424838"),
    "ST1": (13, "e745b7133d60541d85a63aee7f093f6c12046b690342c5b90e473e1bacfae684"),
    "ST2": (14, "8186439c45c12c5357ffeba92e8055def313c668b419e6a754a2f1d28b0aee63"),
    "STCOMMON": (15, "6158b9322d70e5947ae367837113800fe5c2700810e2d7089250f654e59e9619"),
    "ANIM": (17, "c68cfc8dddbdd80b98b53a4d490479f7110d4c1d0039833a5896e0937fb4a369"),
}


class _Snapshot(BytesIO):
    """archive_inputs needs both a zip stream and read_bytes for provenance."""
    def read_bytes(self):
        return self.getvalue()


@dataclass(frozen=True)
class Source:
    members: dict
    raw: dict
    ir: dict
    receipt: dict

    def state(self, number):
        return selected_state(self.ir, number)

    def action(self, number):
        return unique((row for row in self.ir["actions"] if row["action"] == number),
                      f"AIR action {number}")


def _check_slots(meta, definition):
    deps = {key.upper(): value for key, value in meta["dependencies"].items()}
    require(list(deps) == list(SLOTS), "unexpected DEF slot order or membership")
    require(deps["CNS"] == deps["ST"], "CNS must alias ST")
    lines = source_lines(definition)
    for slot, (line, pinned) in SLOTS.items():
        key = lines[line - 1].partition("=")[0].strip().upper()
        require(key == slot, f"unexpected {slot} source line")
        require(meta["memberSha256"][deps[slot]] == pinned, f"unexpected {slot} member")
    return deps


def _select(raw):
    """Prove first-definition selection for both sorts allowed by compareNatural."""
    require(not raw["parseIssues"] and not raw["airDiagnostics"], "unparsed source")
    results = []
    orders = []
    for first in (["ST", "ST0"], ["ST0", "ST"]):
        order = first + ["ST1", "ST2", "CMD", "STCOMMON"]
        info = dict(raw["sourceInfo"], stateCompilerOrder=order)
        ir, proof = select_archive_positive_states(dict(raw, sourceInfo=info))
        require(proof and len({s["number"] for s in ir["states"]}) == len(ir["states"]),
                "unresolved duplicate definition")
        results.append((ir, proof["suppressedDefinitions"]))
        orders.append(order)
    (effective, losers), (other, others) = results
    require(effective["states"] == other["states"] and losers == others,
            "selection depends on unresolved ST/ST0 order")
    # Neither order is certified as *the* order. Preserve that distinction in IR.
    effective["sourceInfo"] = raw["sourceInfo"]
    return effective, orders, losers


def load_source(archive):
    data = Path(archive).read_bytes()
    require(sha256(data).hexdigest() == ARCHIVE, "unexpected S0 archive")
    snapshot = _Snapshot(data)
    sources, air, missing, meta = archive_inputs(snapshot)
    require(not missing and not sources.source_info.get("coordinateScopeError"), "ambiguous DEF")
    require(meta["definitionSha256"] == DEFINITION, "unexpected DEF")
    with ZipFile(snapshot) as package:
        definition = decode(package.read(meta["definition"]))
    deps = _check_slots(meta, definition)
    slots = [k for k in deps if k not in ("CNS", "ANIM")]
    require(sources.source_info["stateCompilerMembers"] == [deps[k] for k in slots],
            "wrong state compiler scope")
    inputs = SourceInputs({k: sources[deps[k]] for k in slots}, info={
        "definitionMember": "DEF", "commandMember": "CMD", "characterCnsMember": "ST",
        "stateCompilerMembers": slots,
    })
    raw = build_ir(inputs, air)
    ir, orders, losers = _select(raw)
    require([s["state"] for s in losers] == [190, 191], "unexpected duplicate group")
    members = dict(inputs, DEF=definition, CNS=inputs["ST"], ANIM=air)
    receipt = {
        "archiveSha256": ARCHIVE, "definitionSha256": DEFINITION, "engine": ENGINE,
        "slots": {k: {"defLine": n, "sha256": meta["memberSha256"][deps[k]]}
                  for k, (n, _) in SLOTS.items()},
        "rawHeaders": len(raw["states"]), "effectiveHeaders": len(ir["states"]),
        "commands": len(ir["commands"]), "actions": len(ir["actions"]),
        "checkedStateOrders": orders, "crossFileSelection": losers,
        "headersBySlot": {k: {str(s["number"]): s["line"] for s in raw["states"]
                              if s["file"] == k} for k in slots},
    }
    return Source(members, raw, ir, receipt)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    args = parser.parse_args()
    print(json.dumps(load_source(args.archive).receipt, indent=2))
