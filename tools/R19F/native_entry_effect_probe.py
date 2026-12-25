"""Probe only native-entry Explod rows against the complete authorized source corpus.
No resource extraction, source expressions, paths, fixture copies or configuration output.
This is narrower than the unified-character source_progress audit; it is not runtime acceptance.
"""
import argparse
from collections import defaultdict
import json
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/MugenImporter"))
from mugen_importer.air import parse_air
from mugen_importer.combat import archive_inputs
from mugen_importer.native_entry_effect import lower
from mugen_importer.source_ir import build_ir
from mugen_importer.source_objects import ObjectGap, ObjectLink


def probe(archive, definition):
    sources, air, _, meta = archive_inputs(archive, definition, act_request="def-default")
    ir = build_ir(sources, air)
    link = ObjectLink(ir, ir, sources, air)
    actions = defaultdict(list)
    for action in parse_air(air)[0]:
        actions[action["action"]].append(action)
    rows = []
    for state in ir["states"]:
        if state["number"] != 5900:  # native root entry, not a character-specific action ID
            continue
        for site, controller in enumerate(state["controllers"]):
            if controller["type"] != "explod":
                continue
            item = {"sourceOrdinal": site, "sourceLine": controller["line"], "operandsLowered": False}
            try:
                lower(controller, actions, link, owner_state=state["number"])
                item["operandsLowered"] = True
            except ObjectGap as err:
                # A public diagnostic field and metadata only. Never emit the source expression or file name.
                item["blockedField"] = err.field
                upstream = re.fullmatch(r"ownpal requires dynamic palette semantics: ([a-z]+) at .+:(\d+)", str(err))
                if upstream:
                    item["paletteController"] = upstream[1]
                    item["paletteControllerLine"] = int(upstream[2])
            rows.append(item)
    return {"archiveSHA256": meta["zipSha256"], "definitionSHA256": meta["definitionSha256"],
            "rows": rows, "runtimeAcceptancePerformed": False}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", required=True, type=Path)
    parser.add_argument("--def-file", required=True)
    args = parser.parse_args()
    print(json.dumps(probe(args.archive, args.def_file), indent=2))
