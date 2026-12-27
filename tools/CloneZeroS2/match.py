"""Two independent live matches. No test or expected state is sent into the candidate."""
from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path
from duel import Duel, check_bytes, mirrored, require, space


# Walk in, block, counter with a sweep, get up and jump in. Once both
# recover, approach and punch on openings, also in the next round.
def policy(count, end, side):
    if count < 130:
        return 0, 0
    if count < 470:
        a = 8 if count < 157 else 256 if count == 158 else 9 if 380 <= count < 385 else 32 if count == 400 else 0
        b = 8 if 157 <= count < 205 else 4 if 220 <= count < 253 else 34 if count == 254 else 0
        return mirrored((a, b), side)
    a, b = end["Roots"][side], end["Roots"][1 - side]
    if end["Phase"] != 2 or not a["Ctrl"] or b["Life"] <= 0:
        return 0, 0
    if abs(b["X"] - a["X"]) > 40:
        key = 8 if b["X"] > a["X"] else 4
    elif b["Ctrl"]:
        key = 256
    else:
        key = 0
    return (0,key) if side else (key,0)


def validate(previous, row, side, f, facts):
    end = row["End"]
    a, b = end["Roots"][side], end["Roots"][1-side]
    require(row["Frame"] == f+1 and end["Round"] in (1,2), "frame or round")
    require(not any(e[0]=="denied" for e in row["Events"]), "unsupported command")
    if previous and previous["Round"] == end["Round"]:
        for old, new in zip(previous["Roots"], end["Roots"]):
            require(new["Life"] == max(0, old["Life"]-old["PendingDamage"]), f"damage f{f}")
            expected = min(3000, old["Power"] + old["GivenPower"] + old["EarnedPower"])
            require(new["Power"] == expected, f"power f{f}")
    elif previous:
        require([a["Life"],b["Life"]] == [1500,1500] and
                a["Power"] == previous["Roots"][side]["Power"] and
                b["Power"] == previous["Roots"][1-side]["Power"] and
                a["State"] == b["State"] == 5900, "reset")
        facts["reset"] = [f,a["Power"],b["Power"]]
    for label, active in (
        ("control",a["Ctrl"] and b["Ctrl"] and end["Phase"] == 2),
        ("lastHit",b["PendingDamage"] == b["Life"] > 0),
        ("zero",b["Life"] == 0),
        ("ko",end["Finish"] == 1 and end["Winner"] == side),
        ("score",end["Wins"][side] == end["Round"]),
        ("down",b["State"] == 5150)):
        if active:
            facts.setdefault(str(end["Round"])+label,f)
    if f < 470:
        for i, actor in enumerate((a,b)):
            if actor["State"] in (40,52,150,151,215,430,635,5000,5001,5070,5071,5110,5120):
                facts.setdefault(f"p{i+1}s{actor['State']}",f)


def match(out, side):
    with Duel(out, True) as native, Duel(out) as live:
        cuts, facts, hashes, checkpoints = [], {}, [], []
        digest, inputs = sha256(), sha256()
        end = None
        for f in range(4300):
            if f%120==0:
                space(out)
            p,q = policy(f,end,side)
            line = f"step {p} {q}"
            # Neither host sees the other's output.
            trial = live.call(line)
            original = native.call(line)
            check_bytes(original, trial, f"P{side+1} f{f}")
            row = json.loads(trial)
            require(row["Input"] == [p,q], "physical input")
            validate(end,row,side,f,facts)
            end = row["End"]
            digest.update(original+b"\n")
            inputs.update((line+"\n").encode())
            hashes.append(sha256(original).digest())
            # Keep actual game objects across round reset and terminal.
            if f == 263 or f in (facts.get("1lastHit"),facts.get("1ko"),facts.get("2control"),
                                 facts.get("2lastHit")) or row["Done"]:
                slot = len(cuts)
                cuts.append(f)
                checkpoints.append(sha256(live.call(f"save {slot}")).hexdigest())
            if row["Done"]:
                break
        require(row["Done"] and end["Wins"][side] == 2 and end["Wins"][1-side] == 0, "match outcome")
        require(len(cuts)==6 and "Reject" in json.loads(live.call("step 0 0")), "terminal")
        require(all(key in facts for key in ("p2s150","p2s151","p2s430","p1s5070","p1s5110",
                                              "p1s5120","p1s635","p1s52","p2s5000","p2s5001","reset")), facts)
        for i in ("1","2"):
            require(facts[i+"lastHit"]+1 == facts[i+"zero"] < facts[i+"ko"] < facts[i+"score"]
                    < facts[i+"down"], "KO clock")
        stats = json.loads(live.call("stats"))
        require(stats["Contacts"] == stats["Reactions"] > 20 and stats["Queries"]>len(hashes), "C# path")
        print("matched", side, stats, cuts, flush=True)
        steps = immediate = 0
        for slot, start in enumerate(cuts):
            restored = live.call(f"load {slot}")
            require(sha256(restored).hexdigest()==checkpoints[slot], "restore")
            end = json.loads(restored)["End"]
            for f in range(start+1,len(hashes)):
                if f%120==0:
                    space(out)
                # Recompute the physical keys from the restored world.
                p,q = policy(f, end, side)
                trial = live.call(f"step {p} {q}")
                require(sha256(trial).digest()==hashes[f], f"P{side+1} cut {start} suffix f{f}")
                end = json.loads(trial)["End"]
                steps += 1
                if slot==0:
                    check_bytes(live.call("save 7"),live.call("load 7"),f"restore f{f}")
                    immediate += 1
            require(json.loads(live.call("stats"))["Done"], "suffix not terminal")
        return dict(winner=side+1, frames=len(hashes), queries=stats["Queries"], contacts=stats["Contacts"],
                    reactions=stats["Reactions"], events=facts, sha256=digest.hexdigest(),
                    inputSha256=inputs.hexdigest(), cuts=cuts, saves=checkpoints, suffixSteps=steps,
                    immediate=immediate, terminalRejected=True)


if __name__ == "__main__":
    p = ArgumentParser(description=__doc__)
    p.add_argument("out", type=Path)
    args = p.parse_args()
    out = args.out.resolve()
    for seat in [0,1]:
        data = match(out,seat)
        (out / f"match{seat}.json").write_text(json.dumps(data, indent=2)+"\n","ascii",newline="\n")
        print("restored", seat, data["suffixSteps"], flush=True)
