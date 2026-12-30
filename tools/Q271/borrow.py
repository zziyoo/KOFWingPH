"""Compile the original owner-local far B body and borrowed receiver chain.

No native observation enters the product. The input is the authorized
pinned archive, original command bank and receiver sprite identities.
This product does not admit a runtime move by itself.
"""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import json
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/"tools/Q269"))
from exchange import base, product
from mugen_importer.ground_body_product import fields, expr, literal, require

RECEIVER={
    "nothitby":{"value"},
    "changeanim2":{"value"},
    "velset":{"x","y"},
    "veladd":{"y"},
    "changestate":{"value"},
    "posset":{"y"},
    "makedust":{"spacing"},
    "selfstate":{"value"},
}

def compile_receiver(site):
    kind=site["type"]
    p, all_, groups=fields(site)
    expected=RECEIVER.get(kind)
    require(expected is not None and (set(p)==expected or
            kind=="velset" and set(p)=={"x"} or kind=="veladd" and set(p)=={"x"}),
            "unlinked borrowed receiver controller")
    require(len(groups)==1 and not all_, "unlinked receiver trigger order")
    if kind=="nothitby":
        require(p["value"]=="SCA","unlinked receiver protection")
        effect={"value":"SCA","time":1}
    else:
        if kind=="changeanim2":
            require(literal(p["value"]) in (231,232),"unlinked borrowed AIR")
        if kind=="changestate":
            require(literal(p["value"])==232,"unlinked borrowed transition")
        if kind=="selfstate":
            require(literal(p["value"]) in (5120,5150),"unlinked owner return")
        effect={k:expr(v) for k,v in p.items()}
    return dict(line=site["line"],kind=kind,all=all_,group=groups[0],effect=effect)

def compile_attack_hit(site,sounds,sparks):
    p,all_,groups=fields(site)
    require(site["type"]=="hitdef" and len(groups)==1,
            "unlinked borrowed HitDef")
    require(p.get("guardflag","").lower()=="m" and p.get("ground.type","").lower()=="low" and
            p.get("p2stateno")=="231" and p.get("p2facing")=="1" and p.get("fall")=="1",
            "unlinked borrowed-hit policy")
    linked={k:int(p.pop(k)) for k in ("p2stateno","p2facing","fall")}
    h=base._hit(p,sounds,sparks,True)
    return dict(line=site["line"],kind="hitdef",all=all_,group=groups[0],effect={**h,**linked})

def generate(archives,engine,products):
    commands=product(products,"commands")
    normals=product(products,"normals")
    digest=base.PACKS["CloneZero2000"]
    def load(archive,owned):
        path,=[p for p in archives.glob("*.zip") if sha256(p.read_bytes()).hexdigest()==archive]
        src,air,missing,prov=base.archive_inputs(path,ikemen_root=None if owned else engine)
        require(not missing and prov["zipSha256"]==archive,"incomplete original source")
        return src,base.build_ir(src,air),prov
    src,ir,prov=load(digest,True)
    peer,peer_ir,peer_prov=load(base.PEER,False)
    bank=normals["owned"]
    require(bank["resources"]["archiveSha256"]==digest and
            sha256(src.sprite_source[1]).hexdigest()==bank["resources"]["spriteSha256"] and
            sha256(peer.sprite_source[1]).hexdigest()==normals["peer"]["resources"]["spriteSha256"],
            "source/target resource mismatch")
    sprites=Counter((s.group,s.image) for s in base.read_sff(src.sprite_source[1]))
    target_sprites=Counter((s.group,s.image) for s in base.read_sff(peer.sprite_source[1]))
    body=base.select(ir,prov,230);header=dict(body["entries"])
    require(len(header)==len(body["entries"]) and
            header["type"]==header["physics"]=="S" and header["movetype"]=="A" and
            header["anim"]=="230" and header["ctrl"]=="0" and header["velset"]=="0,0",
            "unlinked far normal body")
    sounds,sparks=set(),set()
    controllers=[compile_attack_hit(c,sounds,sparks) if c["type"]=="hitdef" else
                 base._controller(c,sounds,sparks,True) for c in body["controllers"]]
    require([c["kind"] for c in controllers]==["velset","velset","attackdist","turn","playsnd",
            "playsnd","hitdef","ctrlset","changestate"],"unlinked far normal controller order")
    require(sounds<=set(map(tuple,bank["resources"]["sounds"])) and
            sparks<={s["action"] for s in bank["sparks"]},"unresolved normal audiovisual reference")
    track=base._track(ir,sprites,230,allow_degenerate=True)
    cmd,=[x for x in commands["owners"] if x["archive"]==digest]
    entry,=[x for x in cmd["entries"] if x["target"]==230]
    attack=dict(state=230,entryLine=entry["line"],header=header,track=track,controllers=controllers)
    borrowed=[]
    for n,expected,typ,vel in (
        (231,["nothitby","changeanim2","velset","veladd","changestate"],"A","0,0"),
        (232,["nothitby","changeanim2","posset","veladd","velset","makedust","selfstate","selfstate"],"L","-4,0")):
        row=base.select(ir,prov,n); h=dict(row["entries"])
        require(len(h)==len(row["entries"]) and h==dict(type=typ,movetype="H",physics="N",velset=vel),
                "unlinked borrowed state header")
        sites=[compile_receiver(c) for c in row["controllers"]]
        require([c["kind"] for c in sites]==expected,"unlinked borrowed body order")
        # ChangeAnim2 selects the attacker's AIR but the target's sprites.
        # Do not silently use the attacker's texture or invent substitutes.
        action,=[a for a in ir["actions"] if a["action"]==n]
        frames=action["frames"]
        times=[f["time"] for f in frames]
        images=[[f["group"],f["image"]] for f in frames]
        require(action["loop_start"] is None and not action["collisions"] and
                times and all(0<t<=600 for t in times[:-1]) and
                (times[-1]==-1 if n==231 else 0<times[-1]<=600) and
                all(not f["flip"] and f["x"] in (-1,0) and f["y"]==0 for f in frames),
                "unlinked borrowed AIR clock or offset")
        missing_images=sorted({tuple(i) for i in images if target_sprites[tuple(i)]!=1})
        require(not missing_images,"unresolved receiver sprite")
        borrowed.append(dict(state=n,header=h,controllers=sites,
            track=dict(action=n,durations=times,sprites=images,
                offsets=[[f["x"],f["y"]] for f in frames],
                airOwner="owned",spriteOwner="peer")))
    return json.dumps(dict(scope="borrowed-normal-source-v1",owner=digest,target=base.PEER,
            attack=attack,borrowed=borrowed),sort_keys=True,separators=(",",":")).encode()

if __name__=="__main__":
    p=ArgumentParser(description=__doc__)
    for key in ("archives","engine","products","out"):p.add_argument("--"+key,type=Path,required=True)
    a=p.parse_args()
    require(not a.out.resolve().is_relative_to(ROOT),"private product output only")
    wire=generate(a.archives,a.engine,a.products)
    with a.out.open("xb") as f:f.write(wire)
    print("borrowed normal source",len(wire),sha256(wire).hexdigest())
