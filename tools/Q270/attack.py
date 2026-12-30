"""Compile owner-local ordered sweep bodies for the pending mixed-host adapter."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json
import re
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/"tools/Q269"))
from exchange import base, product
from trip import compile_hitdef
from mugen_importer.ground_body_product import fields, pair, require


def generate(archives, engine, products, trip):
    geometry=(engine/"src/common.go").read_bytes()
    require(sha256(geometry).hexdigest()==
            "1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b" and
            b"if overlapX >= 0 && overlapY >= 0" in geometry and
            b"A point can also intersect with a box" in geometry,
            "unproved inclusive native geometry")
    commands=product(products,"commands")
    normals=product(products,"normals")
    wire=trip.read_bytes()
    require(sha256(wire).hexdigest()=="f2fc076c21ec1154e01bededb51c49ce3ca4c11ed60c2eeccb6b074ed352deac",
            "unexpected original sweep product")
    result=[]
    for hit_product in json.loads(wire):
        digest=hit_product["archive"]
        owned=digest==base.PACKS["CloneZero2000"]
        require(owned or digest==base.PEER,"unlinked source owner")
        path,=[p for p in archives.glob("*.zip") if sha256(p.read_bytes()).hexdigest()==digest]
        src,air,missing,prov=base.archive_inputs(path,ikemen_root=None if owned else engine)
        require(not missing and prov["zipSha256"]==digest,"incomplete original body")
        ir=base.build_ir(src,air)
        n=hit_product["state"]
        body=base.select(ir,prov,n)
        header=dict(body["entries"])
        require(len(header)==len(body["entries"]) and header["type"]==header["physics"]=="C" and
                header["movetype"]=="A" and header["ctrl"]=="0" and header.get("velset","0,0")=="0,0"
                and header.get("poweradd","0")=="0","unlinked sweep header")
        bank=normals["owned" if owned else "peer"]
        require(bank["resources"]["archiveSha256"]==digest and
                sha256(src.sprite_source[1]).hexdigest()==bank["resources"]["spriteSha256"],"source bank identity")
        sprites=base.Counter((s.group,s.image) for s in base.read_sff(src.sprite_source[1]))
        # Exact pinned native AABB accepts a point or line; no invented
        # min-size rectangle. The previous profile stays strict by default.
        track=base._track(ir,sprites,int(header["anim"]),allow_degenerate=True)
        sounds,sparks=set(),set()
        controllers=[]
        for c in body["controllers"]:
            if c["type"]=="hitdef":
                h=compile_hitdef(c)
                require(h==hit_product["hit"] and len(h["groups"])==1,"sweep source mismatch")
                for key in ("hitsound","guardsound"):
                    sounds.add(tuple(base._pair(h["fields"][key],sound=True)))
                for key in ("sparkno","guard.sparkno"):
                    v=h["fields"][key]
                    require(re.fullmatch(r"[sS]\d+",v),"unlinked external sweep spark")
                    sparks.add(int(v[1:]))
                row=dict(line=h["line"],kind="hitdef",all=h["all"],group=h["groups"][0],effect=h["fields"])
            elif c["type"]=="width":
                p,all_,groups=fields(c)
                require(set(p)=={"value"} and len(groups)==1,"unlinked Width")
                values=pair(p["value"])
                require(len(values)==2 and values[1]==0 and 0<values[0]<=32,"unlinked Width geometry")
                row=dict(line=c["line"],kind="width",all=all_,group=groups[0],effect=dict(value=values))
            else:
                row=base._controller(c,sounds,sparks,owned)
            controllers.append(row)
        expected=(["velset","velset","attackdist","turn","playsnd","playsnd","hitdef","ctrlset","changestate"]
                  if owned else ["width","hitdef","changestate"])
        require([c["kind"] for c in controllers]==expected and
                [c["line"] for c in controllers]==sorted({c["line"] for c in controllers}),
                "unlinked sweep controller order")
        require(sounds<=set(map(tuple,bank["resources"]["sounds"])) and
                sparks<={s["action"] for s in bank["sparks"]},"unresolved sweep audiovisual references")
        cmd,=[x for x in commands["owners"] if x["archive"]==digest]
        entry,=[x for x in cmd["entries"] if x["target"]==n]
        result.append(dict(archive=digest,state=n,header=header,controllers=controllers,
                           track=track,entryLine=entry["line"]))
    require(len(result)==2 and len({x["archive"] for x in result})==2,"both source sweeps")
    return json.dumps(result,sort_keys=True,separators=(",",":")).encode()


if __name__=="__main__":
    p=ArgumentParser(description=__doc__)
    for n in ("archives","engine","products","trip","out"):p.add_argument("--"+n,type=Path,required=True)
    a=p.parse_args()
    require(not a.out.resolve().is_relative_to(ROOT),"private source output only")
    wire=generate(a.archives,a.engine,a.products,a.trip)
    with a.out.open("xb") as f:f.write(wire)
    print("sweep body",len(wire),sha256(wire).hexdigest())
