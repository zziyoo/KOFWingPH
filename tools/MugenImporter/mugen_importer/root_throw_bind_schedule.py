"""Strict finite AIR-element binding schedule; no character or move admission."""
from hashlib import sha256
import json
from pathlib import Path
import re

from .combat import archive_inputs
from .root_throw_real import _action, _ctrl, _int, _parts, _ticks, _compare
from .root_throw_site import ARCHIVE, DEFINITION
from .source_ir import build_ir, selected_state
from .root_throw import require

NATIVE = Path(__file__).resolve().parents[3] / "docs/r19-root-throw-1500"
RECEIPT = "1b865f125025fe0a707f43ce3e714dd391b163ff8749e972ef030e2384dfe62d"


def lower_binds(ir, receiver_number, issuer_number):
    issuer = selected_state(ir, issuer_number)
    ticks = _ticks(_action(ir, int(dict(issuer["entries"])["anim"])))
    require(all(t > 0 for t in ticks), "finite binding animation required")
    edge = [0]
    for t in ticks:
        edge.append(edge[-1]+t)
    def element(node, op):
        first, elapsed = _parts(node,"legacy-animelem",op,2)
        i = _int(first)
        require(1 <= i <= len(ticks) and _int(elapsed) == 0, "non-edge binding")
        return edge[i-1]
    windows = []
    for i, row in enumerate(issuer["controllers"]):
        if row["type"] != "targetbind":
            continue
        fields, gate = _ctrl(issuer,i,"targetbind")
        require(set(fields) <= {"type","pos","time","id","persistent","ignorehitpause"}
                and fields.get("time","1") == "1" and fields.get("id","-1") == "-1"
                and fields.get("persistent","1") == "1" and fields.get("ignorehitpause","0") == "0",
                "unsupported target-bind selector or clock")
        require(re.fullmatch(r"-?\d+\s*,\s*-?\d+", fields["pos"]), "integer coordinate pair required")
        x,y = map(int,fields["pos"].split(","))
        if gate["kind"] == "legacy-animelem":
            start = element(gate,"=")
            end = start+1
        else:
            lo,hi = _parts(gate,"binary","&&",2)
            start,end = element(lo,">="),element(hi,"<")
        require(0 <= start < end <= edge[-1] and -(1<<15) <= x < 1<<15 and -(1<<15) <= y < 1<<15,
                "binding window outside animation")
        windows.append(dict(Ordinal=i,Start=start,End=end,X=x,Y=y))
    require(windows and all(a["End"] <= b["Start"] for a,b in zip(windows,windows[1:])),
            "competing or reordered binding writes")
    return dict(Format=1,Hidden=True,Issuer=issuer_number,Receiver=receiver_number,Duration=edge[-1],Windows=windows)


def recovery_tail(ir):
    state = selected_state(ir,5120)
    out=[]
    for i, expected in ((4,0),(6,0),(7,1)):
        row,gate=_ctrl(state,i,"nothitby")
        require(set(row) == {"type", "value" if expected==0 else "value2", "time"}, "unsupported immunity field")
        if i == 4:
            require(_int(gate)==1,"not refreshed each tick")
        else:
            lhs,rhs=_parts(gate,"binary","=",2)
            require(lhs["kind"]=="symbol" and lhs["value"]=="animtime" and
                    _int(_parts(rhs,"unary","-",1)[0])==1,"missing final-element immunity")
        attr=row["value" if expected==0 else "value2"].replace(" ","").upper()
        require(attr in ("SCA",",NT,ST,HT"),"unproved recovery mask")
        out.append(dict(ordinal=i,slot=expected,mask="state-all" if attr=="SCA" else "throw-all",
                        duration=int(row["time"]),on="always" if i == 4 else "last-tick"))
    require(_compare(_ctrl(state,8,"changestate")[1],"animtime") == 0 and
            _ctrl(state,8,"changestate")[0]["value"]=="0","unproved recovery exit")
    return out


def observe(plan, folder=NATIVE):
    receipt_bytes=(folder/"receipt.json").read_bytes()
    require(sha256(receipt_bytes).hexdigest()==RECEIPT,"unexpected native receipt")
    receipt=json.loads(receipt_bytes)
    require(receipt["archive"]==ARCHIVE and receipt["definition"]==DEFINITION,"unexpected native input")
    expected={t:(w["X"],w["Y"]) for w in plan["Windows"] for t in range(w["Start"],w["End"])}
    results=[]
    for side in (0,1):
        key=f"nt{side}"
        data=(folder/(key+".jsonl")).read_bytes()
        require(sha256(data).hexdigest()==receipt["cases"][key]["traceSha256"],"native trace changed")
        rows=[json.loads(l) for l in data.splitlines()]
        ends={(r[0],r[2]):r for r in rows if r[1]=="end"}
        binds=[r for r in rows if r[1]=="bind"]
        require([r[6] for r in binds]==list(expected),"uncovered or reordered binding clock")
        acquire,=[r for r in rows if r[1]=="acquire"]
        require(acquire[4]==800 and acquire[28][1]==129,"not normal throw")
        for bind in binds:
            tick,local=bind[0],bind[6]
            x,y=expected[local]
            target,=[r for r in rows if r[0]==tick and r[1]=="bound"]
            end=ends[tick,1-side]
            require(bind[2]==side and bind[4]==plan["Issuer"] and bind[5]==side and
                    target[4]==plan["Receiver"] and target[5]==side and
                    target[28]==[bind[3],x,y] and target[14:16]==[bind[3],1] and
                    end[14:16]==[bind[3],0] and end[11]==bind[11]+bind[13]*x and end[12]==bind[12]+y,
                    "target relation, binding coordinates or timing diverged")
        payment,=[r for r in rows if r[1]=="paid"]
        returned,=[r for r in rows if r[1]=="self"]
        results.append(dict(seat=side,traceSha256=sha256(data).hexdigest(),bindings=len(binds),
                            contact=acquire[0],payment=payment[0],self=returned[0]))
    return results


def compile_normal(archive):
    source,air,missing,meta=archive_inputs(archive)
    require(not missing and meta["zipSha256"]==ARCHIVE and meta["definitionSha256"]==DEFINITION,
            "unexpected or incomplete source")
    ir=build_ir(source,air)
    entry,_=_ctrl(selected_state(ir,800),2,"hitdef")
    require(entry["attr"].replace(" ","").upper()=="S,NT" and entry["p1stateno"]=="810"
            and entry["p2stateno"]=="820","unproved normal-throw ownership")
    plan=lower_binds(ir,820,810)
    observed=observe(plan)
    return plan,observed,recovery_tail(ir)


def main():
    import argparse
    p=argparse.ArgumentParser()
    p.add_argument("archive",type=Path)
    p.add_argument("image",type=Path)
    p.add_argument("--hidden",action="store_true",required=True)
    p.add_argument("--receipt",type=Path,required=True)
    args=p.parse_args()
    require(not args.image.exists() and not args.receipt.exists(),"refusing to overwrite evidence")
    plan,observed,tail=compile_normal(args.archive)
    data=(json.dumps(plan,sort_keys=True,separators=(",",":"))+"\n").encode()
    result=dict(imageSha256=sha256(data).hexdigest(),hidden=True,nativeRerun=False,
                partialSchedule=True,fullRouteLinked=False,observations=observed,
                bindingControllers=len(plan["Windows"]),wakeUpTail=tail,wakeUpOverlapAdmitted=False)
    args.image.write_bytes(data)
    args.receipt.write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")

if __name__=="__main__":
    main()
