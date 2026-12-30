"""Authenticate the source-owned global slide request; never use observed logs."""
from argparse import ArgumentParser
from pathlib import Path
from hashlib import sha256
from borrow import base, fields, require
from mugen_importer.action_assets import source_sounds
from mugen_importer.ground_body_product import encode, expr
import json,re

def compile_slide(site):
    p,all_,groups=fields(site)
    require(site["type"]=="playsnd" and set(p)=={"value","channel","lowpriority"},
            "unsupported borrowed global request")
    m=re.fullmatch(r"[Ss](\d+),\s*(\d+)",p["value"])
    require(m is not None and p["channel"].isdigit() and p["lowpriority"]=="1" and
        all_==[expr("P2MoveType = H")] and groups==[[expr("P2StateNo = 232")]],
        "unlinked slide audio policy")
    g,i=map(int,m.groups())
    return dict(line=site["line"],kind="playsnd",all=all_,groups=groups,
                effect=dict(group=g,sample=i,channel=int(p["channel"]),lowPriority=True))

def generate(archives,products):
    digest=base.PACKS["CloneZero2000"]
    path,=[p for p in archives.glob("*.zip") if sha256(p.read_bytes()).hexdigest()==digest]
    src,air,missing,prov=base.archive_inputs(path)
    require(not missing and prov["zipSha256"]==digest,"unresolved source")
    raw=(products/"root.json").read_bytes()
    root=json.loads(raw)
    require(root["archiveSha256"]==digest and sha256(raw).hexdigest()=="2f5610133a1d2c04889b7d1be5a9225ac9f9b3fc21c7ff8cfb20cb373d1b0f9a","unlinked root")
    ir=base.build_ir(src,air)
    row,=[c for state in ir["states"] if state["number"]==-2 for c in state["controllers"]
           if c["line"]==699 and c["file"]==prov["dependencies"]["st1"]]
    compiled=compile_slide(row)
    # Traverse the pinned normalized root to confirm that the original
    # controller guard and location are actually the ones the host evaluates.
    def find(v):
        if isinstance(v,dict):
            if v.get("line")==compiled["line"] and v.get("kind")==compiled["kind"]:yield v
            for x in v.values():yield from find(x)
        elif isinstance(v,list):
            for x in v:yield from find(x)
    guard,=find(root["states"])
    require(guard["all"]==compiled["all"] and guard["groups"]==compiled["groups"] and
            not guard["ignoreHitPause"] and guard["persistent"]==1 and guard["effect"] is None,
            "root slide guard mismatch")
    e=compiled["effect"]
    sounds=source_sounds(path,prov["definition"])
    require(f'{e["group"]},{e["sample"]}' in sounds,"unresolved source slide sample")
    return encode(dict(scope="borrowed-normal-global-v1",owner=digest,root=sha256(raw).hexdigest(),
        sourceSha=prov["memberSha256"][row["file"]],slide=compiled))

if __name__=="__main__":
    ap=ArgumentParser(description=__doc__)
    for k in ("archives","products","out"):ap.add_argument("--"+k,type=Path,required=True)
    a=ap.parse_args()
    require(not a.out.resolve().is_relative_to(Path(__file__).resolve().parents[2]),"private output only")
    b=generate(a.archives,a.products)
    with a.out.open("xb") as out:out.write(b)
    print(len(b),sha256(b).hexdigest())
