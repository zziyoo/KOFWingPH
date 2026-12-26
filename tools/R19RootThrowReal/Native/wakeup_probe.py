"""Unrun F7 native boundary probes; requires the intact pinned F6 Windows room.

No fixture injects state, position, life or HitDef. The first throw and
approach use the previous real chase inputs, then vary a second command.
A miss without a corresponding immunity check is not proof of immunity.
"""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import sys

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/"tools/R19RootThrowContracts/Native"))
from capture import scenario,replay

def plan(seat, edge, kind):
    case=scenario("chase",seat)
    # First throw and the witnessed post-return physical walk.
    pads=[p for p in case["pads"] if p[2]<292]
    forward,back=(4,8) if seat else (8,4)
    if kind=="nt":
        start=edge
        pads.append([seat,292,start-1,forward])
        pads.append([seat,start,start,forward|256])
    else:
        # F6: fourth directional/button sample selects 1500,
        # its active element starts 40 logical frames later.
        start=edge-43
        pads.append([seat,292,start-1,forward])
        for i,keys in enumerate((2,2|back,back,16)):
            pads.append([seat,start+i,start+i,keys])
    return dict(seat=seat,frames=edge+90,opponent="mirror",pads=pads)

def summary(rows,seat,edge,kind):
    initial=[r for r in rows if r[1]=="acquire" and r[0]<=94]
    if len(initial)!=1 or initial[0][0]!=94 or initial[0][2]!=seat:
        raise ValueError("first physical throw did not match the chase control")
    commits=[r for r in rows if r[1]=="acquire" and r[0]>94]
    attr=129 if kind=="nt" else 1025
    rejects=[r for r in rows if r[1]=="immune" and r[2]==1-seat and r[28][1]==attr
             and edge-2<=r[0]<=edge+3]
    checks=[dict(t=r[0],state=r[4],slots=r[29],attr=r[28][1]) for r in rows
            if r[1]=="mask-check" and r[2]==1-seat and r[28][1]==attr and edge-2<=r[0]<=edge+3]
    masks=[dict(t=r[0],kind=r[1],state=r[4],slots=r[29]) for r in rows
           if r[1] in ("mask-before","mask-after","end") and len(r)>29 and r[2]==1-seat and 370<=r[0]<=385]
    before=[r for r in rows if r[1]=="end" and r[0]==edge-1]
    return dict(seat=seat,edge=edge,kind=kind,requested=plan(seat,edge,kind),
                acquired=[r[0] for r in commits],immune=[r[0] for r in rejects],
                checks=checks,masks=masks,
                preceding=[dict(state=r[4],time=r[6],x=r[11]) for r in before],
                verdict="acquired" if commits else "observed-rejection" if rejects else "unclassified-miss")

def main():
    p=argparse.ArgumentParser()
    p.add_argument("work",type=Path,help="intact private F6 observer and match directory")
    p.add_argument("--slot-observer",action="store_true",help="use the separately built F7 slot observer")
    args=p.parse_args()
    work=args.work.resolve()
    d=json.loads((ROOT/"docs/r19-root-throw-real/native.json").read_bytes())
    exe=work/"engine/Ikemen_GO.exe"
    expected=d["observer"]
    if args.slot_observer:
        from build_wakeup import PIN
        manifest=json.loads((work/"engine/wakeup-observer.json").read_bytes())
        if manifest["pin"]!=PIN: raise ValueError("unexpected slot observer source pin")
        expected=manifest["observerSha256"]
    if hashlib.sha256(exe.read_bytes()).hexdigest()!=expected:
        raise ValueError("requires exact pinned observer")
    results=[]
    for seat in (0,1):
        for kind,edges in (("nt",range(369,388)),("st",range(380,389))):
            for edge in edges:
                spec=plan(seat,edge,kind)
                captures=[]
                for mode in (0,1):
                    room=f"wake-{kind}-{edge}-{seat}-{mode}"
                    if (work/room).exists():
                        raise ValueError("use a fresh private output directory")
                    shutil.copytree(work/"match",work/room)
                    rows=replay(work,dict(spec,room=room),bool(mode))
                    captures.append(rows)
                    (work/room/"observed.json").write_text(json.dumps(summary(rows,seat,edge,kind),indent=2)+"\n")
                # The existing F3/F4 proof normalizes only Go's nil vs
                # empty target slices after SaveState. Keep all slot data.
                for stream in captures:
                    for row in stream:
                        row[16]=row[16] or []
                        row[26]=row[26] or []
                a=[r for r in captures[0] if r[1]!="loaded"]
                b=[r for r in captures[1] if r[1]!="loaded"]
                if a!=b: raise ValueError("native restore diverged")
                loaded={(r[0],r[2]):r[3:] for r in captures[1] if r[1]=="loaded"}
                if loaded!={(r[0],r[2]):r[3:] for r in b if r[1]=="end"}:
                    raise ValueError("native restored state differs or is absent")
                results.append(summary(a,seat,edge,kind))
    (work/"wakeup-receipt.json").write_text(json.dumps(results,indent=2)+"\n")

if __name__=="__main__":
    main()
