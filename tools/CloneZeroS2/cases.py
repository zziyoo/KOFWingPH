"""Mirrored physical-input experiments branching from a single controllable cut."""
from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path

from duel import Duel, check_bytes, mirrored, require, space


def cases():
    # name, walk duration, input changes relative to end of walk, defender,
    # frames after walk, expected attack and reaction states
    for i, key in enumerate((128,256,16,32)):
        yield f"far{i}", 19, {1:key}, 0, 108 if i==3 else 84, 200+i*10, [231,232,5120] if i==3 else [5000,5001]
        yield f"near{i}", 27, {1:key}, 0, 80, 205+i*10, [5000,5001]
        yield f"low{i}", 27, {1:key|2}, 0, 116 if i==3 else 84, 400+i*10, [5070,5071,5110,5120] if i==3 else [5000,5001]
        for jump, walk, offset in ((1,27,0),(9,5,5)):
            yield f"air{jump}-{i}", walk, {**dict.fromkeys(range(5),jump),20:key}, 0, 60, 600+i*10+offset, [5000,5001]
    yield "highGuard",27,{1:256},8,78,215,[120,130,150,151,140]
    yield "lowGuard",27,{1:34},10,78,430,[120,131,152,153,140]
    yield "sweepHigh",27,{1:34},8,116,430,[130,5070,5071,5110,5120]
    yield "jumpLow",27,{**dict.fromkeys(range(5),1),20:32},10,68,630,[5010,5011]
    yield "jumpHigh",27,{**dict.fromkeys(range(5),1),20:32},8,76,630,[150,151]
    yield "sitting",27,{1:256},2,84,215,[5010,5011]
    yield "noAirGuard",27,{1:256},9,94,215,[5020,5030,5035,5040,52]
    yield "whiff",22,{1:128},0,35,200,[]
    yield "forward",27,{1:136},0,140,260,[5000,5030,5050,5100,5101,5110,5120]
    yield "jumpOut",27,{**dict.fromkeys(range(5),1),20:32},8,76,630,[120,130,140]
    yield "twoKicks",0,{1:48},0,55,220,[5000,5001]
    yield "link",27,{1:128,9:128},0,70,205,[5000,5001]
    yield "blockedLink",27,{1:128,9:128},8,70,205,[150]
    for name,key,edge in (("short",128,7),("long",256,55)):
        for delta in [0,1]:
            yield name+str(delta),27,{1:key,edge+delta:136},0,128,205 if key==128 else 215,[5000,5001]
    yield "duringPause",27,{1:256,22:136},0,130,215,[5000,5001]
    yield "interrupt",27,{1:256},-1,86,215,[]
    yield "simultaneous",27,{1:128},-2,86,205,[]


def check_case(label, seq, attack, expected, side):
    roots = [row["End"]["Roots"] for row in seq]
    actors = [pair[side] for pair in roots]
    victims = [pair[1-side] for pair in roots]
    states = [a["State"] for a in actors]
    reactions = [b["State"] for b in victims]
    require(attack in states, (label,"action",sorted(set(states))))
    cursor = -1
    for n in expected:
        require(n in reactions[cursor+1:], (label,n,sorted(set(reactions))))
        cursor = reactions.index(n,cursor+1)
    for a,b in zip(actors,victims):
        require(a["State"] != 154 and b["State"] != 154, "air guard")
        if b["State"] in (231,232) and not b["Pending"]:
            require(b["Owner"]==side and b["AnimOwner"]==side and b["Anim"]==b["State"], "borrowed state")
    if attack==230:
        require(all(b["Owner"]==1-side and b["AnimOwner"]==1-side
                    for b in victims if b["State"]==5120 and not b["Pending"]), "return")
    if label in ("highGuard","lowGuard","jumpHigh","whiff"):
        require(victims[-1]["Life"]==1500, "guard or whiff")
    if label in ("whiff","jumpOut"):
        require(all(not a["Contact"] for a in actors), "expected miss")
    if expected and label!="jumpOut" and not any(s in (150,152) for s in expected):
        require(victims[-1]["Life"] < 1500, (label,"no damage"))
    if label=="interrupt":
        require(5000 in states and actors[-1]["Life"]<1500 and victims[-1]["Life"]==1500, "interrupt")
    if label=="simultaneous":
        require(actors[-1]["Life"]<1500 and victims[-1]["Life"]<1500, "trade")
    if label in ("short0","short1","long0","long1"):
        index = (7 if label.startswith("short") else 55) + int(label[-1])
        require(actors[index-1]["Contact"]==(3 if label.startswith("short") else 5)+int(label[-1]), "window")
        require((265 in states)==label.endswith("0"), (label,sorted(set(states))))
    if label=="duringPause":
        require(actors[22]["HitPause"] and actors[22]["State"]==215 and states.index(265)==51, "pause input")
    if label=="blockedLink":
        require(states[9]==200 and reactions.count(150)>=2 and victims[-1]["Life"]==1500, "blocked link")
    if label=="link":
        require(sum(1 for row in seq for e in row["Events"] if e[:4]==["request",side,0,205])==2, "second press")
    require(actors[-1]["Ctrl"] and victims[-1]["Ctrl"], (label,"ctrl",states[-1],reactions[-1]))
    return [actors[-1]["Life"],victims[-1]["Life"],actors[-1]["Power"],victims[-1]["Power"]]


def run(out):
    with Duel(out,True) as native, Duel(out) as live:
        def step(pair, where):
            a,b = pair
            cmd = f"step {a} {b}"
            left = live.call(cmd)
            right = native.call(cmd)
            check_bytes(right,left,where)
            return left

        def rewind():
            check_bytes(native.call("load 0"),live.call("load 0"),"initial cut")

        def cut(slot):
            state = live.call(f"save {slot}")
            check_bytes(state,live.call(f"load {slot}"),"immediate restore")
            return sha256(state).hexdigest()

        digest = sha256()
        for f in range(130):
            row = step((0,0),f"intro {f}")
            digest.update(row+b"\n")
            end = json.loads(row)["End"]
            require(all(x["Ctrl"]==(f>=123) for x in end["Roots"]), "ctrl")
        check_bytes(native.call("save 0"),live.call("save 0"),"initial save")
        common = digest.hexdigest()
        results = []
        for label, walk, presses, guard, ticks, attack, expected in cases():
            space(out)
            twins = []
            for side in [0,1]:
                rewind()
                rows, inputs, checks, seq = [], [], [], []
                previous = None
                for i in range(-walk,ticks):
                    a = (4 if label=="whiff" else 8) if i<0 else presses.get(i,0)
                    b = 0 if i<0 else (128 if i==(2 if guard==-1 else 1) else 0) if guard<0 else guard
                    if i >= (10 if guard==9 else 48) or (label in ("jumpLow","jumpHigh") and i<19):
                        b = 0
                    keys = mirrored((a,b),side)
                    raw = step(keys,f"{label} P{side+1} {i}")
                    rows.append(sha256(raw).digest())
                    digest.update(raw+b"\n")
                    inputs.append(keys)
                    if i<0:
                        continue
                    row = json.loads(raw)
                    require(not any(e[0]=="denied" for e in row["Events"]), (label,i,"denied"))
                    seq.append(row)
                    actors = row["End"]["Roots"]
                    status = [(r["State"],r["Life"],r["Ctrl"],r["HitPause"],r["PendingDamage"]) for r in actors]
                    if status!=previous or i in presses:
                        checks.append(cut(7))
                    previous = status
                    if i==max(presses):
                        cut(1)
                outcome = check_case(label,seq,attack,expected,side)
                # Reload a non-adjacent checkpoint and verify each subsequent tick.
                live.call("load 1")
                start = walk+max(presses)+1
                for j,(a,b) in enumerate(inputs[start:],start):
                    actual = live.call(f"step {a} {b}")
                    require(sha256(actual).digest()==rows[j], (label,side,"suffix",j))
                twins.append(dict(outcome=outcome, frames=len(rows), suffix=len(rows)-start,
                                  cuts=len(checks), saves=sha256("".join(checks).encode()).hexdigest(),
                                  framesHash=sha256(b"".join(rows)).hexdigest()))
            results.append(dict(case=label, seats=twins))
            print(label, twins[0]["outcome"],twins[1]["outcome"],flush=True)
        stats = json.loads(live.call("stats"))
        # Refuse before fallback even when the original would have accepted the move.
        refused = []
        for side in [0,1]:
            for keys,target,line in (([2,10,136],1000,653),([8]*28+[0,264],800,708),([144],700,755)):
                rewind()
                for k in keys[:-1]:
                    step(mirrored((k,0),side),"refusal prefix")
                a,b=mirrored((keys[-1],0),side)
                original = json.loads(native.call(f"step {a} {b}"))
                blocked = json.loads(live.call(f"step {a} {b}"))
                require(any(e[:4]==["site",side,0,f"CMD@{line}"] for e in original["Events"]), ("original",line))
                require(["denied",side,target,line] in blocked["Events"], ("candidate",line))
                require(not any(e[:3]==["request",side,0] and e[3]>=200 for e in blocked["Events"]), "fallthrough")
                for _ in range(18):
                    current = json.loads(live.call("step 0 0"))["End"]
                    require(current["Roots"][side]["State"]<200 and not current["Projectiles"]
                            and all(h["State"] not in (9000,9001) for h in current["Helpers"]), "leak")
                refused.append([side,target,line])
        for command in ("step 64 0","step 0 512","step -1 0","load 6","save 8"):
            require("Reject" in json.loads(live.call(command)), "bad control accepted")
        rewind()
        return dict(opening=130, openingSha256=common, ordinarySha256=digest.hexdigest(),
                    rows=results, denied=refused, rejectedPackets=5, callsIncludingSuffix=stats)


if __name__=="__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("out",type=Path)
    out=parser.parse_args().out.resolve()
    data=run(out)
    (out/"cases.json").write_text(json.dumps(data,indent=2)+"\n","ascii",newline="\n")
