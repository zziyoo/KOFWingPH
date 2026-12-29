"""Verify F2 projections, replay, sampled damage bands, binding and recovery."""
import json
import math
from pathlib import Path
import struct
import sys

from capture_live import HP, ROOT
from cases import FRAMES, scenario
from native import CASE, sha
from verify import OUT as F2, PIN, normalize

OUT = ROOT / "docs/r19-root-throw-live/native"
# Raw life bands in the pinned -2 rules. No percentage calculation.
BANDS = [(9, .24), (110, .48), (221, .52), (332, .64), (443, .68), (554, .80),
         (665, .84), (776, .88), (887, .92), (999, .96), (1500, 1.)]


def f32(v):
    return struct.unpack("<f", struct.pack("<f", v))[0]


def read(path, spec):
    raw = path.read_bytes()
    body = json.loads(raw)
    assert body["scenario"] == spec, path
    return [normalize(r) for r in body["rows"]], sha(raw)


def projection(r):
    if r[1] == "paid":
        assert len(r[-1]) == 12
        return [*r[:-1], r[-1][:4]]
    if r[1] == "end":
        assert len(r[-1]) == 8
        return [*r[:-1], r[-1][:3]]
    return r


def payment(r, ends, seat):
    t = r[0]
    before, after = ends[t-1], ends[t]
    source_id, add, debit, kill, absolute, v5, f1, base, custom, super_mul, fall_mul, defense = r[-1]
    assert r[2] == 1-seat and source_id != before[3] and r[4:7] == [1502, seat, 101]
    assert (kill, absolute, v5, f1, base, super_mul, fall_mul) == (True, False, 0, 1, 100, 1, 1)
    life = before[10]
    factor = next(m for upper, m in BANDS if life <= upper)
    assert f32(custom) == f32(1 / f32(factor))
    expected_defense = f32(f32(base * f32(custom)) / 100)
    assert defense == expected_defense
    assert add == -math.ceil((32 + v5) * f1 * 1000 / 145)
    # computeDamage uses math.Round, not ties-to-even.
    expected = math.floor(min(life, max(1, -add / defense)) + .5)
    assert debit == expected and r[10] == after[10] == life - expected
    assert after[24] == (after[10] > 0)
    return [t, life, v5, f1, add, factor, base, custom, super_mul, fall_mul, defense, absolute, kill, debit, r[10]]


def resumed(a, b, start, seat, name):
    dead = name == "lethal"
    transfer = start + 152
    own = start + (186 if dead else 198)
    cross = name in ("cross", "poison")
    rise = own + (26 if dead else 84 if cross else 53)
    wake = rise + 27
    s = a[start][13]
    assert s == (1 if seat == 0 else -1)
    assert b[start][14] == -1 and b[start+1][14:16] == [a[start][3], 0] and b[start+2][14] == -1
    assert f32(b[start+1][11]) == f32(f32(a[start+1][11]) + 85*s)
    assert b[start+1][12] == 0 and b[start+1][13] == -s
    if start == 516:
        assert [a[start][11]*s, b[start][11]*s, a[start+1][11]*s, b[start+1][11]*s] == [265, 295, 205, 290]
    x, y, vy = f32(b[start+1][11]), 0, f32(-8.4)
    body = 0
    for t in range(transfer, own):
        r = b[t]
        if not r[20]:
            if body > 4:
                vy = f32(vy + f32(.66))
            x = max(-295, min(295, f32(x + f32(10.8)*s)))
            y = f32(y + vy)
            body += 1
        assert r[4:7] == [1406, seat, body]
        assert f32(r[11]) == x and f32(r[-1][3]) == f32(-10.8), (name, t, x, r)
        assert f32(r[12]) == y and f32(r[-1][4]) == vy, (name, t, vy, y, r)
        assert (y >= 0 and vy > 0) == (t == own-1)
    assert b[own][4:7] == [5100, 1-seat, 1]
    if not cross:
        assert b[own][-1][3:5] == [-8.1, 0] and b[own+4][-1][3:5] == [-8.1, -4.1]
        assert b[own+4][4] == 5101
        if own + 23 < len(b):
            assert b[own+23][4] == 5110
    assert a[own][16] == [b[own][3]] and b[own][26]
    if rise < len(b):
        assert b[rise][4] == (5150 if dead else 5120)
        assert a[rise-1][16] and b[rise-1][26] and not a[rise][16] and not b[rise][26]
        assert b[rise][25] == (65536 if dead else 32768)
    if not dead and not cross and wake < len(b):
        assert b[wake][4] == 0 and b[wake][19]
    # Retain only milestones and changed state numbers. Full F2 input traces are already tracked.
    times = {start, start+1, start+2, start+101, start+102, transfer, own-1, own}
    times.update(t for t in range(transfer, own) if abs(b[t][11]) == 295 and abs(b[t-1][11]) < 295)
    times.update(t for t in range(own+1, min(wake+1, len(b))) if b[t][4] != b[t-1][4])
    return [[t, a[t][11], b[t][11], b[t][12], *b[t][-1][3:7], a[t][13], b[t][14], b[t][15],
             *b[t][4:7], b[t][25], bool(a[t][16]), bool(b[t][26]), b[t][19], b[t][-1][7]] for t in sorted(times)]


def verify(work):
    receipt = json.loads((F2 / "receipt.json").read_bytes())
    assert receipt["engine"] == PIN and receipt["archive"] == CASE["archiveSha256"]
    report = dict(engine=PIN, archive=receipt["archive"], definition=receipt["definition"],
                  observer=sha((work / "engine/Ikemen_GO.exe").read_bytes()),
                  paidColumns="t before var5 fvar1 request band base custom super fall finalDefense absolute kill debit after".split(),
                  motionColumns="t ax bx by bvx bvy xmin xmax facingA binder remaining stateB libB timeB moveTypeB forward reverse ctrlB finalDefenseB".split(),
                  cases={}, sweep={})
    for name in FRAMES:
        for seat in (0, 1):
            key = f"{name}{seat}"
            spec = scenario(name, seat)
            plain, p = read(work/f"{key}-0.json", spec)
            replay, q = read(work/f"{key}-1.json", spec)
            assert plain == [r for r in replay if r[1] != "loaded"], key
            ends = [r for r in plain if r[1] == "end"]
            assert [[r[0], "loaded", *r[2:]] for r in ends] == [r for r in replay if r[1] == "loaded"], key
            expected = (F2/f"{key}.jsonl").read_bytes().replace(b"\r\n", b"\n")
            checksum = sha(expected)
            assert checksum == receipt["cases"][key]["traceSha256"]
            assert [projection(r) for r in plain] == [json.loads(line) for line in expected.splitlines()], key
            a = ends[seat::2]
            b = ends[1-seat::2]
            payments, motion = [], []
            if name in {"hit", "shift", "guard", "cross", "poison", "lethal", "ko", "repeat"}:
                payments = [payment(r, b, seat) for r in plain if r[1] == "paid"]
                starts = [r[0] for r in plain if r[1] == "acquire"]
                assert len(payments) == len(starts) == (2 if name == "repeat" else 1)
                for start in starts:
                    motion.extend(resumed(a, b, start, seat, name))
            report["cases"][key] = dict(frames=len(a), plain=p, restored=q, f2Projection=checksum, paid=payments, motion=motion)
    for hp in HP:
        spec = dict(scenario("hit", 0), life=hp, frames=201)
        rows, digest = read(work/f"life-{hp}.json", spec)
        b = [r for r in rows if r[1] == "end" and r[2] == 1]
        paid, = (r for r in rows if r[1] == "paid")
        assert paid[0] == 196 and b[195][10] == hp
        report["sweep"][hp] = dict(plain=digest, paid=payment(paid, b, 0))
    assert len(report["cases"]) == 24 and sum(x["frames"] for x in report["cases"].values()) == 7512
    OUT.mkdir(parents=True, exist_ok=True)
    compact = lambda obj: json.dumps(obj, separators=(",", ":"))
    lines = [compact({k: v for k, v in report.items() if k not in {"cases", "sweep"}})]
    for kind in ("cases", "sweep"):
        lines.extend(compact(dict(kind=kind, key=key, **v)) for key, v in report[kind].items())
    (OUT / "observed.jsonl").write_bytes(("\n".join(lines)+"\n").encode())
    print("24/24 F2 timelines and every snapshot matched, 7512 frames;", len(HP), "additional paid-only probes")


if __name__ == "__main__":
    if not __debug__:
        raise ValueError("Run with assertions enabled")
    verify(Path(sys.argv[1]).resolve())
