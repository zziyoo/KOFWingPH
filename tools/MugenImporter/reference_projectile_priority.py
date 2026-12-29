"""Probe Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0 projectile trades.

Pass --source LOCAL_CHECKOUT/src and --go PATH_TO_GO. No checkout is fetched.
The host supplies two roots, literal controller operands, synthetic AIR frames
and positions. Native collision and tick methods run with stage, drawing and
fighter contacts disabled. No full match, movement or fighter data is needed.
Only aggregate scenario counts leave the temporary build directory.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory


# Complete Git blob IDs. Ranges are inclusive, one-based and apply only to
# these bytes. Keep the implementation in the local upstream checkout.
BLOBS = {
    'char.go': '82c17cfd35a9a404979b97f0aa708b10a441e837',
    'system.go': '3d1adce48d8ad64babb590fe865af41966612029',
    'common.go': 'a741eab79603480e04b31b126971a21dcec71e7c',
    'anim.go': '5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6',
    'bytecode.go': 'f8e6981c11a59f191220192473ba185c3e5bb9f1',
}


def program(source):
    files = {}
    for name, expected in BLOBS.items():
        raw = (source / name).read_bytes()
        if hashlib.sha1(f'blob {len(raw)}\0'.encode() + raw).hexdigest() != expected:
            raise ValueError('Unexpected reference blob for ' + name)
        files[name] = raw.decode('utf8').splitlines()

    def take(name, *spans):
        return '\n'.join(line for start, end in spans for line in files[name][start - 1:end])

    return '\n'.join([
        HOST,
        # Native constants, Projectile, isActive, pauseStatus and owner lookup.
        take('char.go', (292, 296), (2613, 2620), (2628, 2698), (2778, 2793),
             (3376, 3383), (3401, 3407)),
        # Complete flagProjCancel, cancelHits, getClsn, sortOthersByDistance,
        # tradeDetection and tick, including the zero-hit continuation test.
        take('char.go', (2928, 3229)),
        take('anim.go', (699, 708)),
        # Min/Max, trigonometry, Abs, rectangle intersection, slice cleanup, normalization.
        take('common.go', (68, 84), (104, 110), (121, 126), (291, 438),
             (1940, 1949), (1999, 2007)),
        # playerID, zEnabled, zAxisOverlap, clsnOverlap, globalCollision and globalTick.
        take('system.go', (1711, 1729), (2127, 2129), (2147, 2209),
             (2706, 2718), (3218, 3229)),
        # Use both assignments in the actual creation switch. The fixture
        # supplies integer literals rather than running the expression VM.
        'func assign(p *Projectile, c *Char, field int, exp [1]literal) { switch field {',
        take('bytecode.go', (8783, 8787)),
        'default: panic("unexpected input field") } }',
        CASES,
    ])


HOST = r'''package main

import (
    "encoding/json"
    "fmt"
    "math"
    "sort"
)

type literal int32
func (v literal) evalI(*Char) int32 { return int32(v) }
const (
    projectile_projhits = iota
    projectile_projpriority
    SCF_disabled
    CSF_destroy
)

type HitDef struct {
    teamside int
    affectteam, air_juggle int32
    pausetime [2]int32
    attack_depth [2]float32
}
type AnimFrame struct { Clsn1, Clsn2 [][4]float32 }
type Animation struct { frames []AnimFrame; curelem int32 }
type Rotation struct{}
type Projection int32
type PalFX struct{}
type AfterImage struct{}
type texture struct{}
func (texture) step() { panic("unexpected shader") }
type CustomShader struct { name string; sTime, time int32; tex1, tex2 texture }
func (*CustomShader) clear() { panic("unexpected shader") }

type Char struct { id, pcid, pctime int32; pctype ProjContact }
func (*Char) scf(int) bool { return false }
func (*Char) csf(int) bool { return false }
type CharList struct { idMap map[int32]*Char }
func (*CharList) collisionDetection() {}
func (*CharList) tick() {}
type Stage struct{}
func (*Stage) tick() {}
type System struct {
    chars [2][]*Char
    projs [2][]*Projectile
    charList CharList
    hitDetectionSort []*Char
    projectileTradeSort []*Projectile
    zmin, zmax float32
    pausetime, supertime, matchTime int32
    stage Stage
}
var sys System
'''


CASES = r'''
var counts = map[string]int{}
func check(label string, ok bool) {
    if !ok { panic(label) }
}

func reset() {
    sys = System{}
    sys.charList.idMap = make(map[int32]*Char)
    for side := range sys.chars {
        c := &Char{id: int32(101 + side), pcid: -1, pctime: -1}
        sys.chars[side] = []*Char{c}
        sys.charList.idMap[c.id] = c
    }
}

func shot(side int, id int32, x float32, points, hits, pause int32) *Projectile {
    c := sys.chars[side][0]
    box := AnimFrame{Clsn2: [][4]float32{{-3, -3, 3, 3}}}
    p := &Projectile{
        status: ProjActive, id: id, playerno: side, ownerId: c.id,
        anim: &Animation{frames: []AnimFrame{box}}, pos: [3]float32{x, 0, 0},
        localscl: 1, zScale: 1, clsnScale: [2]float32{1, 1}, facing: float32(1-2*side),
        hitdef: HitDef{affectteam: 1, teamside: side, pausetime: [2]int32{pause, 19}},
        remove: true, removetime: 60,
    }
    assign(p, c, projectile_projpriority, [1]literal{literal(points)})
    assign(p, c, projectile_projhits, [1]literal{literal(hits)})
    sys.projs[side] = append(sys.projs[side], p)
    return p
}

// Expectations use the two original priorities, independently of execution order.
func outcome(p *Projectile, own, other, hits, pause int32) {
    remaining := own
    if own > other { remaining-- } else { hits-- }
    check("priority and hit budgets", p.priority == own && p.priorityPoints == remaining && p.hits == hits)
    c := p.owner()
    if hits == 0 {
        check("cancellation", p.status == ProjCancel && p.hitpause == 0 &&
            c.pctype == PC_Cancel && c.pcid == p.id && c.pctime == 0)
    } else {
        if pause < 0 { pause = 0 }
        check("survivor", p.isActive() && p.hitpause == pause && c.pcid == -1 && c.pctime == -1)
    }
}

func pairs() {
    priorities := []int32{0, 1, 2, 3, 10, 64}
    for _, a := range priorities {
        for _, b := range priorities {
            for ha := int32(1); ha <= 3; ha++ {
                for hb := int32(1); hb <= 3; hb++ {
                    for _, pause := range [][2]int32{{0, 0}, {4, 1}, {-2, 5}} {
                        reset()
                        left := shot(0, 15, 0, a, ha, pause[0])
                        right := shot(1, 36, 0, b, hb, pause[1])
                        sys.globalCollision()
                        outcome(left, a, b, ha, pause[0])
                        outcome(right, b, a, hb, pause[1])
                        switch {
                        case a == b: counts["equal"]++
                        case a > b: counts["higherFirst"]++
                        default: counts["higherSecond"]++
                        }
                    }
                }
            }
        }
    }
}

func chains() {
    for side := 0; side < 2; side++ {
        reset()
        winner := shot(side, 17, 0, 2, 1, 0)
        first := shot(1-side, 21, 0, 1, 1, 0)
        sys.globalCollision()
        check("first spent one point", winner.isActive() && winner.priorityPoints == 1 &&
            winner.priority == 2 && winner.hits == 1 && first.status == ProjCancel)
        sys.globalTick()
        next := shot(1-side, 22, 0, 1, 1, 0)
        sys.globalCollision()
        check("winner ties next opponent", winner.status == ProjCancel && next.status == ProjCancel &&
            first.hits == 0 && winner.hits == 0 && winner.priorityPoints == 1)
        counts["winnerRetested"]++
    }

    // A sorted outer projectile reaches zero and is marked cancelled, yet
    // one more equal trade can take it negative before the inner loop stops.
    for _, order := range [][3]int{{0,1,2},{0,2,1},{1,0,2},{1,2,0},{2,0,1},{2,1,0}} {
        for side := 0; side < 2; side++ {
            reset()
            one := shot(side, 1, 0, 1, 1, 0)
            var many [3]*Projectile
            for _, i := range order {
                many[i] = shot(1-side, [3]int32{30, 10, 20}[i], [3]float32{1, 2, -2}[i], 1, 1, 0)
            }
            sys.globalCollision()
            check("singleton cancelled", one.status == ProjCancel)
            if side == 0 {
                check("nearest then smaller ID", one.hits == -1 && many[0].status == ProjCancel &&
                    many[1].status == ProjCancel && many[2].isActive() && many[2].hits == 1 &&
                    many[0].owner().pcid == 10)
                counts["distanceAndId"]++
            } else {
                check("outer storage order", one.hits == 0 && many[order[0]].status == ProjCancel &&
                    many[order[1]].isActive() && many[order[2]].isActive())
                counts["outerOrder"]++
            }
        }
    }
    reset()
    p := shot(0, 10, 0, 3, 1, 3)
    for id := int32(1); id <= 3; id++ { shot(1, id, 0, 1, 1, 0) }
    sys.globalCollision()
    check("same-pass priority decay", p.priorityPoints == 1 && p.hits == 0 &&
        p.status == ProjCancel && p.hitpause == 0 && sys.chars[1][0].pcid == 3)
    counts["samePassDecay"]++
}

func timing() {
    // Trade checks still run on an active pair with hitpause. Consecutive
    // checks can overwrite the previous pause or clear it on cancellation.
    for _, freeze := range []string{"none", "super", "pause"} {
        reset()
        a := shot(0, 4, 0, 1, 2, 4)
        b := shot(1, 5, 0, 1, 2, 2)
        if freeze == "super" { sys.supertime = 4 }
        if freeze == "pause" { sys.pausetime = 4 }
        a.pauseBool, b.pauseBool = a.pauseStatus(), b.pauseStatus()
        a.hitpause, b.hitpause = 7, 7
        sys.globalCollision()
        check("existing pause does not block trade", a.hits == 1 && b.hits == 1 &&
            a.hitpause == 4 && b.hitpause == 2)
        sys.globalTick()
        if freeze == "none" {
            check("same tick pause deduction", a.hitpause == 3 && b.hitpause == 1 && a.freezeflag)
        } else {
            check("global pause holds timers", a.hitpause == 4 && b.hitpause == 2)
        }
        sys.globalCollision()
        check("repeat contact", a.status == ProjCancel && b.status == ProjCancel &&
            a.hitpause == 0 && b.hitpause == 0)
        counts["pausedRetests"]++
    }
    for _, remove := range []bool{false, true} {
        reset()
        p := shot(0, 7, 0, 2, 2, 0)
        shot(1, 8, 0, 2, 1, 0)
        sys.globalCollision()
        check("trade consumes one hit", p.hits == 1 && p.isActive())
        p.remove, p.contactflag = remove, true // synthetic fighter contact input to tick
        sys.globalTick()
        check("contact shares hits", p.hits == 0 && !p.contactflag &&
            ((remove && p.status == ProjHit) || (!remove && p.isActive())))
        counts["sharedHits"]++
    }
    reset()
    zero := shot(0, 4, 0, 1, 0, 0)
    other := shot(1, 5, 0, 1, 1, 0)
    sys.globalCollision()
    check("live zero-hit entry", zero.hits == -1 && zero.status == ProjCancel && other.status == ProjCancel)
    counts["zeroHits"]++
}

func geometry() {
    for _, label := range []string{"edge", "gap", "cross", "noClsn2", "facing", "z", "sameTeam"} {
        reset()
        a := shot(0, 8, 0, 1, 1, 0)
        b := shot(1, 9, 6, 1, 1, 0)
        switch label {
        case "gap": b.pos[0] += 0.125
        case "cross":
            a.pos[0], b.pos[0], a.oldPos[0], b.oldPos[0] = 10, -10, -10, 10
        case "noClsn2":
            b.pos[0] = 0
            frame := b.anim.CurrentFrame()
            frame.Clsn1, frame.Clsn2 = frame.Clsn2, nil
        case "facing":
            b.pos[0] = 12
            b.anim.CurrentFrame().Clsn2 = [][4]float32{{10, -1, 11, 1}}
        case "z": sys.zmax, b.pos[2] = 20, 8
        case "sameTeam": b.hitdef.teamside = a.hitdef.teamside
        }
        sys.globalCollision()
        want := label == "edge" || label == "facing"
        check(label, (a.status == ProjCancel) == want && (b.status == ProjCancel) == want)
        counts["geometryAndTeam"]++
    }
}

func main() {
    pairs()
    chains()
    timing()
    geometry()
    data, err := json.Marshal(counts)
    if err != nil { panic("bad metrics") }
    fmt.Println(string(data))
}
'''


def run(source, go):
    text = program(source)
    with TemporaryDirectory(prefix='projectile-trades-') as folder:
        work = Path(folder)
        (work / 'probe.go').write_text(text, encoding='utf8')
        env = dict(os.environ, GO111MODULE='off', GOENV='off', GOWORK='off', GOFLAGS='',
                   GOTOOLCHAIN='local', GOPROXY='off', GOSUMDB='off', CGO_ENABLED='0',
                   GOCACHE=str(work / 'cache'), GOPATH=str(work / 'modules'),
                   GOTMPDIR=str(work), HOME=str(work), XDG_CONFIG_HOME=str(work / 'config'))
        result = subprocess.run([go, 'run', '-trimpath', 'probe.go'], cwd=work, env=env,
                                text=True, capture_output=True, timeout=180)
        if result.returncode:
            raise RuntimeError(result.stderr.replace(str(work), '<temp>'))
        counts = json.loads(result.stdout)
    return dict(scenarios=sum(counts.values()), counts=counts)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, required=True)
    parser.add_argument('--go', default='go')
    args = parser.parse_args()
    print(json.dumps(run(args.source, args.go), sort_keys=True))
