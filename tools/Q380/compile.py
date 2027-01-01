"""Recompile original negative banks; no authored archive contents are checked in."""
import hashlib,json,shutil,sys
from pathlib import Path
from mugen_importer.combat import archive_inputs
from mugen_importer.ordered_selection import compile_negative

archives,engine,baseline,output=map(lambda p:Path(p).resolve(),sys.argv[1:])
files={hashlib.sha256(p.read_bytes()).hexdigest():p for p in archives.glob("*.zip")}
for seat in range(5):
    src=baseline/"banks"/str(seat);dst=output/"banks"/str(seat);dst.mkdir(parents=True,exist_ok=True)
    bank=json.loads((src/"source-action-bank.json").read_bytes())
    command=(src/"source-command-bank.json").read_bytes()
    sources,air,gaps,prov=archive_inputs(files[bank["archive"]],bank["definition"])
    if sources.source_info.get("stateCompilerMembers") is None and not getattr(sources,"native_common",None):
        sources,air,gaps,prov=archive_inputs(files[bank["archive"]],bank["definition"],ikemen_root=engine)
    assert not gaps and prov["zipSha256"]==bank["archive"]
    neg=compile_negative(sources,air,command,bank["archive"])
    old=json.loads((src/"source-ordered-negative.json").read_bytes())
    assert all(neg[k]==old[k] for k in ("archive","commandBank","commandSource","engine","executableMembers","commonSource"))
    wire=json.dumps(neg,ensure_ascii=True,sort_keys=True,separators=(",",":")).encode()
    manifest=json.loads((src/"source-unified-root.json").read_bytes())
    manifest["products"]["source-ordered-negative.json"]=hashlib.sha256(wire).hexdigest()
    for name in ("source-action-bank.json","source-command-bank.json","source-ordered-selection.json"):
        shutil.copyfile(src/name,dst/name)
    (dst/"source-ordered-negative.json").write_bytes(wire)
    (dst/"source-unified-root.json").write_text(json.dumps(manifest,separators=(",",":")),encoding="utf8")
    print(f"seat {seat}: negative controllers {sum(len(p['controllers']) for p in neg['phases'])}",flush=True)
