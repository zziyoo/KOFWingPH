"""Validate F4 raw native trials, then export only numeric rows and exact pad tapes."""
import json
from math import floor
from pathlib import Path
import sys
from capture import ROOT, FRAMES, pad_tape, scenario
from build import PIN
from native import CASE, sha
from verify import normalize

OUT = ROOT / "docs/r19-root-throw-contracts/native"
COLUMNS = ("frame tag seat entity state library time animation element elementTime life x y facing "
           "binder remaining targets hitId pending ctrl paused hitPause globalPause round alive moveType targetedBy attr detail")


def load(path, spec):
    raw = path.read_bytes()
    trial = json.loads(raw)
    assert trial["scenario"] == spec, path
    rows = [normalize(r) for r in trial["rows"]]
    return rows, sha(raw)


def paths(work, name, seat):
    key = name + str(seat)
    if name == "long":
        base = work / "batch"
        return (base/("isolated" if seat else "solo")/(key+".json"),
                base/("reload1" if seat else "reload")/(key+".json"))
    return work/f"{key}-0.json", work/f"{key}-1.json"


def lines(rows):
    return "".join(json.dumps(r,separators=(",",":"))+"\n" for r in rows).encode()


def with_loads(rows):
    # finishThrow logs both roots, then both roots again after the native SaveState/LoadState.
    for i, row in enumerate(rows):
        yield row
        if row[1:3] == ["end",1]:
            for root in (rows[i-1],row):
                yield [root[0],"loaded",*root[2:]]


def check_case(name, seat, spec, rows):
    ends = [r for r in rows if r[1] == "end"]
    assert [(r[0],r[2]) for r in ends] == [(t,s) for t in range(spec["frames"]) for s in (0,1)]
    assert not any(r[1] == "loaded" for r in rows)
    assert all(r[2] in (0,1) and r[3] == ends[r[2]][3] for r in rows)
    a, b = ends[seat::2], ends[1-seat::2]
    origin = 126 if name == "clock" else 125
    for r in ends:
        assert r[28][:3] == [origin-2, origin+r[0], origin+r[0]+1]
    events = {tag:[r[0] for r in rows if r[1] == tag] for tag in
              ("acquire","p2","bind","bound","paid","send","active","pause","self")}
    assert a[0][10] == 1500 and b[0][10] == spec.get("life",1500)
    assert a[0][3] != b[0][3]
    assert not events["active"]
    expected = {
        "swap": [94,516], "triple": [94,516,938], "chase": [94,432],
        "long": [94+422*i for i in range(9)], "shiftko": [95],
        "outer": [], "beyond": [], "away": [154], "wide": [154], "follow": [154]
    }.get(name, [94])
    assert events["acquire"] == events["p2"] == expected
    assert events["bound"] == events["bind"] == [t+1 for t in expected]
    assert events["paid"] == [t+102 for t in expected]
    assert events["send"] == [t+152 for t in expected]
    balances = {
        "swap": [1279,1279], "triple": [1279,1058,837], "chase": [1279,1058],
        "spare": [1], "lethal": [0], "shiftko": [0],
        "long": [1279,1058,837,634,448,271,130,15,0]
    }.get(name, [1279] if expected else [])
    assert events["self"] == [t+(198 if hp else 186) for t,hp in zip(expected,balances)]
    assert events["pause"] == [
        t+152+((origin+t)%2)+4*i for t,hp in zip(expected,balances) if hp for i in range(6)
    ]
    for t in events["pause"]:
        for root in (a,b):
            for offset in (1,2):
                frozen = root[t+offset]
                assert frozen[20] and frozen[22] == 3-offset
                assert frozen[4:13] == root[t][4:13]
    records = {tag:[r for r in rows if r[1]==tag] for tag in ("acquire","p2","bound","life","paid","send","self")}
    assert all(len(v)==len(expected) for v in records.values())
    occupied = set()
    for i,(start,hp) in enumerate(zip(expected,balances)):
        issuer = (1-seat) if name == "swap" and i else seat
        giver, taker = ends[issuer::2], ends[1-issuer::2]
        source, receiver = giver[start][3], taker[start][3]
        assert all(records[tag][i][2] == issuer for tag in ("acquire","life","send"))
        assert all(records[tag][i][2] == 1-issuer for tag in ("p2","bound","paid","self"))
        assert records["acquire"][i][28] == [receiver,1025,1,1500]
        assert records["p2"][i][28] == [source,1025,True,1]
        assert giver[start][4:7] == [1501,issuer,0] and taker[start][4:7] == [1502,issuer,0]
        assert giver[start][18] and taker[start][18]
        assert not giver[start+1][18] and not taker[start+1][18]
        assert records["bound"][i][28] == [source,85,0]
        assert taker[start+1][14:16] == [source,0] and taker[start+2][14] == -1
        assert abs((taker[start+1][11]-giver[start+1][11])*giver[start][13]-85)<.0001
        assert records["life"][i][8:10] == [17,0] and records["send"][i][8:10] == [29,0]
        payment = records["paid"][i]
        assert payment[10] == hp and payment[2] == 1-issuer
        before = taker[start+101][10]
        assert payment[28][:5] == [source,-221,before-hp,True,False]
        assert payment[28][5:8] == [0,1,100] and payment[28][9:11] == [1,1]
        assert payment[28][2] == min(before, max(1,floor(221/payment[28][-1]+.5)))
        assert taker[start+152][4:7] == [1406,issuer,1]
        landing = events["self"][i]
        assert taker[landing][4:7] == [5100,1-issuer,1]
        assert taker[landing+4][4] == 5101 and taker[landing+23][4] == 5110
        release = landing + (53 if hp else 26)
        occupied.update(range(start, release))
        for t in range(start, release):
            assert giver[t][16] == [receiver] and taker[t][26] == [[source,1]]
            assert taker[t][5] == (issuer if t<landing else 1-issuer)
            assert taker[t][17] == 1500
            assert not taker[t][16] and not giver[t][26]
        assert taker[release][4] == (5120 if hp else 5150)
        assert not taker[release][26] and not giver[release][16]
        if hp:
            assert taker[landing+80][4] == 0 and taker[landing+80][19]
        else:
            assert not taker[release][24] and taker[release+1][23] == 4
    assert all(not r[16] and not r[26] for r in ends if r[0] not in occupied)
    if name in ("near","far","close","edge","outer","beyond"):
        _, first, last, _ = spec["pads"][0]
        gap = 140-(last-first+1)*3.08203125
        assert abs(abs(b[94][11]-a[94][11])-gap)<.0001
    if name in ("outer","beyond"):
        assert a[94][4] == 1500 and a[131][19] and a[132][4] == 0
        assert all(r[4]==0 and not r[26] for r in b)
    if name in ("walk","chase"):
        assert a[292][4] == 20 and a[292][19] and a[292][16]
    if name == "recast":
        assert a[296][4] == a[336][4] == 1500 and a[336][16]
        assert not a[345][16] and a[373][19] and a[374][4]==0
    if name == "swap":
        assert a[714][11] == (227.5 if seat else -227.75)
    if name in ("away","wide","follow"):
        assert a[4][28][3] == -2.6197267 and b[4][28][3] == 2.6197267
        assert all(b[t][28][3] == -8.1 for t in range(352,375))
        assert b[375][28][3] == -6.8850007 and b[404][28][3] == -.06180921 and b[405][28][3] == 0
        assert [abs(b[t][11]) for t in (352,356,357,404)] == {
            "away": [22.25]*4, "wide": [184.4735,184.4735,192.5735,375.82343],
            "follow": [22.25,22.25,26.25,122.26583]
        }[name]
    if name == "away":
        assert b[352][11] == b[352][28][6-seat]
    return dict(inputs={"life":1500, **spec}, rows=len(rows), origin=origin, **events)


def manifest():
    return dict(engine=PIN, archive=CASE["archiveSha256"], definition=CASE["definitionSha256"],
                columns=COLUMNS.split(),
                endDetail="epoch gameTime nextGameTime localVx vy xmin xmax finalDefense".split(),
                paidDetail="sourceId request actual kill absolute var5 fvar1 base custom super fall finalDefense".split())


def samples():
    for name in (*FRAMES, "long"):
        for seat in (0,1):
            yield name+str(seat), name, seat, scenario(name,seat)


def export(work):
    report = manifest()
    report["observer"] = sha((work/"engine/Ikemen_GO.exe").read_bytes())
    report["longObserver"] = sha((work/"batch/engine/Ikemen_GO.exe").read_bytes())
    report["cases"] = {}
    report["batchCrossCheck"] = {}
    OUT.mkdir(parents=True,exist_ok=True)
    for key,name,seat,spec in samples():
        raw, replay = paths(work,name,seat)
        room = replay.parent if name == "long" else work/("run-"+key)
        assert json.loads((room/"input.json").read_bytes()) == pad_tape(spec,True), key
        if name == "long":
            assert json.loads((raw.parent/"input.json").read_bytes()) == pad_tape(spec), key
        rows, first = load(raw,spec)
        restored, second = load(replay,spec)
        assert restored == list(with_loads(rows)), key
        case = report["cases"][key] = check_case(name,seat,spec,rows)
        payload = lines(rows)
        case.update(rawSha256=[first,second], traceSha256=sha(payload), restoredTraceSha256=sha(lines(restored)))
        if key in ("swap0","triple0"):
            check = work/"batch/check"
            if key == "swap0":
                assert json.loads((check/"input.json").read_bytes()) == pad_tape(spec)
            else:
                assert json.loads((check/"sequence.json").read_bytes()) == [pad_tape(spec)]
            batch, digest = load(check/(key+".json"),spec)
            assert batch == rows, key
            report["batchCrossCheck"][key] = dict(rawSha256=digest,traceSha256=sha(lines(batch)))
        (OUT/f"{key}.jsonl").write_bytes(payload)
        print(key,case["acquire"],case["paid"],case["self"])
    report["frames"] = sum(c["inputs"]["frames"] for c in report["cases"].values())
    report["restoredFrames"] = report["frames"]
    (OUT/"receipt.json").write_bytes((json.dumps(report,indent=2)+"\n").encode())


def published():
    # Check the public projection and reconstruction of the normalized restore stream.
    # Reproducing the private raw digests requires fresh native captures.
    report = json.loads((OUT/"receipt.json").read_bytes())
    for k,v in manifest().items():
        assert report[k] == v, k
    cases = report["cases"]
    assert len(cases) == 38 and set(cases) == {key for key,*_ in samples()}
    assert all(len(bytes.fromhex(report[k]))==32 for k in ("observer","longObserver"))
    assert set(report["batchCrossCheck"]) == {"swap0","triple0"}
    assert {p.stem for p in OUT.glob("*.jsonl")} == set(cases)
    for key,name,seat,spec in samples():
        case = cases[key]
        raw = (OUT/f"{key}.jsonl").read_bytes().replace(b"\r\n",b"\n")
        assert sha(raw) == case["traceSha256"], key
        rows = [json.loads(line) for line in raw.splitlines()]
        for k,v in check_case(name,seat,spec,rows).items():
            assert case[k] == v, (key,k)
        assert all(len(r) == len(report["columns"]) for r in rows), key
        assert sha(lines(with_loads(rows))) == case["restoredTraceSha256"], key
        assert len(case["rawSha256"]) == 2 and len(set(case["rawSha256"])) == 2, key
        assert all(len(bytes.fromhex(d)) == 32 for d in case["rawSha256"]), key
        if key in report["batchCrossCheck"]:
            assert report["batchCrossCheck"][key]["traceSha256"] == case["traceSha256"], key
    frames = sum(c["inputs"]["frames"] for c in cases.values())
    assert frames == report["frames"] == report["restoredFrames"] == 24114
    print(f"verified {len(cases)} trials, {frames} plain and restored ticks")


if __name__ == "__main__":
    if not __debug__:
        raise ValueError("assertions required")
    if sys.argv[1] != "--published":
        export(Path(sys.argv[1]).resolve())
    published()
