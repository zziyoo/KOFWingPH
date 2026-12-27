"""Observe actual StateDef registration, shadowing and execution in two real archives."""
from hashlib import sha256
import argparse
from pathlib import Path
import observe


def instrument(engine, observed):
    src = engine / 'src'
    cc = src / 'compiler.go'
    rep = observe.replace
    rep(cc, 'isZss := HasExtension(filename, ".zss")',
        'isZss := HasExtension(filename, ".zss")\n\tq7Fallback := false')
    rep(cc, 'filename = zssAlt', 'filename = zssAlt\n\t\t\t\tq7Fallback = true')
    rep(cc, 'auditLoad(c.playerNo, filename)',
        'q7File(c.playerNo,filename,isZss,q7Fallback)\n\tauditLoad(c.playerNo, filename)')
    rep(cc, 'if existInThisFile[c.stateNo] {\n\t\t\tmsg :=',
        'if existInThisFile[c.stateNo] {\n\t\t\tq7Definition(c.playerNo,filename,c.i+1,c.stateNo,nil,states[c.stateNo],false)\n\t\t\tmsg :=')
    rep(cc, 'if _, ok := states[c.stateNo]; !ok || (!negoverride && c.stateNo < 0) {',
        'q7Definition(c.playerNo,filename,auditHeader,c.stateNo,sbc,states[c.stateNo],states[c.stateNo] == nil)\n'
        '\t\tif _, ok := states[c.stateNo]; !ok || (!negoverride && c.stateNo < 0) {')
    rep(cc, '// Duplicate StateDef check. ZSS crashes', 'q7Line := c.i\n\t\t\t// Duplicate StateDef check. ZSS crashes')
    rep(cc, 'if _, ok := states[c.stateNo]; !ok || c.stateNo < 0 {',
        'q7Definition(c.playerNo,filename,q7Line,c.stateNo,sbc,states[c.stateNo],states[c.stateNo] == nil)\n'
        '\t\t\tif _, ok := states[c.stateNo]; !ok || c.stateNo < 0 {')
    rep(src / 'root_probe.go', 'old := auditContextNow\n\tstate := c.ss.no',
        'q7Done := q7Execution(c,sb,initializing)\n\told := auditContextNow\n\tstate := c.ss.no')
    rep(src / 'root_probe.go', 'return func() { auditContextNow = old }',
        'return func() { q7Done(); auditContextNow = old }')
    (src / 'q7.go').write_bytes(Path(__file__).with_name('common.go.in').read_bytes().replace(b'\r\n', b'\n'))
    observed['compiler.go'] = sha256(cc.read_bytes()).hexdigest()


CASES = {}


def add(name, actor, side, keys):
    CASES[name] = dict(side=side, actor=actor, peer='Terry98', rounds=1, seconds=30, stop=130, keys=keys)


for prefix, actor in (('kyo', 'KyoOrochiType'), ('kriz', 'Krizalid')):
    for side, forward, back in ((1, 'R', 'L'), (2, 'L', 'R')):
        for key, dx in (('N', ''), ('F', forward), ('B', back)):
            name = prefix if side == 1 and key == 'N' else f'{prefix}{side}{key}'
            add(name, actor, side, [dict(Side=side, From=25, To=37, Keys='U' + dx)])
        if prefix == 'kyo':
            add('walk' + str(side), actor, side, [dict(Side=side, From=25, To=40, Keys=forward)])
            add('cross' + str(side), actor, side, [dict(Side=3-side, From=10, To=30, Keys=back),
                dict(Side=3-side, From=31, To=40, Keys='U' + back)])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--work', required=True, type=Path)
    parser.add_argument('--archives', required=True, type=Path)
    parser.add_argument('--engine', required=True, type=Path)
    parser.add_argument('--libs', required=True, type=Path)
    parser.add_argument('--case', choices=CASES)
    parser.add_argument('--build-only', action='store_true')
    args = parser.parse_args()
    base = args.work.resolve()
    observe.guard(base)
    if not args.case:
        base.mkdir()
        observe.stage(base, args.engine.resolve(), args.libs.resolve(), args.archives.resolve(), instrument)
    if not args.build_only:
        for name in ([args.case] if args.case else CASES):
            observe.match(base, name, **CASES[name])
