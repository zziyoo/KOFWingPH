"""Compare independent native timelines, every save/load and both root identities."""
import json
from pathlib import Path
import sys
from build import PIN
from cases import scenario, FRAMES
from native import sha, CASE

COLUMNS = ("frame tag seat entity state library time animation element elementTime life x y facing "
           "binder remaining targets hitId pending ctrl paused hitPause globalPause round alive moveType targetedBy attr detail")
OUT = Path(__file__).resolve().parents[2] / "docs/r19-root-throw-1500"


def normalize(row):
    # SaveState copies nil Go slices to empty slices. No sorting, clock or numeric tolerance.
    assert len(row) == len(COLUMNS.split())
    row[16] = row[16] or []
    row[26] = row[26] or []
    return row


def check(work, name, a):
    key = name + str(a)
    spec = scenario(name, a)
    hashes, data = [], []
    for mode in (0, 1):
        raw = (work / f"{key}-{mode}.json").read_bytes()
        hashes.append(sha(raw))
        log = json.loads(raw)
        assert log["scenario"] == spec
        data.append([normalize(r) for r in log["rows"]])
    rows, replay = data
    assert rows == [r for r in replay if r[1] != "loaded"], key
    ends = [r for r in rows if r[1] == "end"]
    assert [(r[0], r[2]) for r in ends] == [(t, p) for t in range(spec["frames"]) for p in range(2)]
    assert [[r[0], "loaded", *r[2:]] for r in ends] == [r for r in replay if r[1] == "loaded"]
    b = 1-a
    def at(t, seat):
        return ends[2*t + seat]
    def events(kind):
        return [r for r in rows if r[1] == kind]
    def times(kind):
        return [r[0] for r in events(kind)]
    issuer, receiver = at(0, a)[3], at(0, b)[3]
    assert issuer != receiver
    assert not events("active"), "receiver fallback observed: re-audit"
    for row in ends:
        epoch, before, after = row[-1]
        assert epoch == ends[0][-1][0] and before == ends[0][-1][1]+row[0] and after == before+1
    if name in ("hit", "guard", "ko", "lethal", "cross", "poison", "repeat", "shift"):
        starts = [94, 516] if name == "repeat" else [95 if name == "shift" else 94]
        assert times("acquire") == times("p2") == starts
        assert times("bind") == times("bound") == [s+1 for s in starts]
        assert times("life") == times("paid") == [s+102 for s in starts]
        assert times("send") == [s+152 for s in starts]
        for i, s in enumerate(starts):
            assert events("acquire")[i][-1] == [receiver, 1025, 1, 1500]
            assert events("p2")[i][-1] == [issuer, 1025, True, 1]
            assert [r[1:3] for r in rows if r[0] == s and r[1] != "end"] == [
                ["request", b], ["p2", b], ["acquire", a], ["request", a]]
            assert events("bound")[i][-1] == [issuer, 85, 0]
            assert at(s+1, b)[14:16] == [issuer, 0] and at(s+2, b)[14] == -1
            assert events("life")[i][6:9] == [101, 1501, 17]
            assert events("send")[i][6:9] == [151, 1501, 29]
            paid = events("paid")[i][-1]
            assert paid[:2] == [issuer, -221] and paid[2] == at(s+101,b)[10]-at(s+102,b)[10]
            assert at(s+152, b)[4:7] == [1406, a, 1]
            end = s+(186 if name == "lethal" else 198)
            assert all(at(t, b)[5] == a and at(t, a)[16] == [receiver] and [x[0] for x in at(t,b)[26]] == [issuer]
                       for t in range(s,end))
            assert at(end, b)[4:7] == [5100, b, 1] and at(end, a)[16] == [receiver]
            for p in (r for r in events("pause") if s <= r[0] <= end):
                assert p[2] == b and p[4] == 1406 and p[6] < 12 and at(p[0], b)[28][1] % 2 == 0
                assert [at(p[0]+j, b)[22] for j in range(4)] == [0, 2, 1, 0]
    if name == "shift":
        assert times("self") == [293] and times("pause") == list(range(247, 268, 4))
        assert [r[6] for r in events("pause")] == list(range(0, 12, 2))
    elif name in ("hit", "guard", "ko"):
        assert times("acquire") == times("p2") == [94]
        assert events("acquire")[0][-1] == [receiver, 1025, 1, 1500]
        assert events("p2")[0][-1] == [issuer, 1025, True, 1]
        assert at(94, a)[4:7] == [1501, a, 0] and at(94, b)[4:7] == [1502, a, 0]
        assert at(94, b)[18:20] == [True, False] and at(94, a)[18]
        assert times("bind") == times("bound") == [95]
        assert events("bound")[0][-1] == [issuer, 85, 0]
        assert at(95, b)[14:16] == [issuer, 0] and at(96, b)[14] == -1
        assert times("paid") == times("life") == [196] and events("life")[0][8] == 17
        assert at(196, b)[10] == (85 if name == "ko" else 1279)
        assert times("send") == [246] and events("send")[0][8] == 29
        assert at(246, b)[4:7] == [1406, a, 1]
        assert times("pause") == list(range(247, 268, 4))
        assert times("self") == [292] and at(292, b)[4:7] == [5100, b, 1]
        assert at(292, a)[16] == [receiver]
        if name == "hit":
            assert at(344, a)[16] == [receiver] and not at(345, a)[16] and not at(345, b)[26]
    elif name == "lethal":
        assert times("paid") == [196] and at(195, b)[10] == 1 and at(196, b)[10] == 0
        assert not at(196, b)[24] and at(197, b)[23] == 3 and not times("pause")
        assert times("send") == [246] and times("self") == [280]
        assert at(280, b)[4:6] == [5100, b] and at(314, b)[4] == 5150
    elif name == "nt":
        assert times("acquire") == [51] and events("acquire")[0][-1][1] == 129
        assert at(51, a)[4] == 810 and at(51, b)[4:6] == [820, a]
    elif name == "immune":
        assert 94 in times("immune") and times("acquire") == [114]
        assert events("acquire")[0][2] == b and not at(94, a)[16]
    elif name == "whiff":
        assert at(94, a)[4] == 1500 and not any(events(k) for k in ("acquire","p2","bound","paid","send"))
    elif name == "block":
        assert times("acquire") == [54] and events("acquire")[0][-1][2] == 2
        assert at(54, b)[4] == 150 and not events("p2")
    elif name == "repeat":
        assert times("acquire") == [94, 516] and times("paid") == [196, 618]
        assert times("send") == [246, 668] and times("self") == [292, 714]
        assert not at(515, a)[16] and at(516, a)[16] == [receiver] and at(618, b)[10] == 1058
    elif name in ("cross", "poison"):
        assert times("acquire") == [94] and times("paid") == [196] and times("send") == [246]
        assert at(95, b)[4:6] == [1502, a] and at(246, b)[4:6] == [1406, a]
        assert times("self") == [292] and at(292, b)[4:6] == [5100, b]
    else:
        raise ValueError("unverified case " + key)
    text = "".join(json.dumps(r, separators=(",", ":"))+"\n" for r in rows)
    return text, dict(inputs=spec, rows=len(rows), rawSha256=hashes, traceSha256=sha(text.encode()),
                      **{k:times(k) for k in ("acquire", "paid", "send", "active", "pause", "self")})


def verify(work, names):
    OUT.mkdir(exist_ok=True)
    result = dict(engine=PIN, binary=sha((work/"engine/Ikemen_GO.exe").read_bytes()),
                  archive=CASE["archiveSha256"], definition=CASE["definitionSha256"],
                  columns=COLUMNS.split(), cases={})
    for name in names:
        for seat in range(2):
            key = name + str(seat)
            text, receipt = check(work, name, seat)
            (OUT/(key+".jsonl")).write_bytes(text.encode())
            result["cases"][key] = receipt
            print(key, receipt["acquire"], receipt["self"])
    (OUT/"receipt.json").write_text(json.dumps(result, indent=2)+"\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    if not __debug__:
        raise ValueError("Assertions required")
    verify(Path(sys.argv[1]), sys.argv[2:] or FRAMES)
