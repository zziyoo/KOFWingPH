"""Private first-round crouch observations. Requires the exact native inventory."""
import argparse
import gzip
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT/'tools/Q124'))
from native import PACKS, copy_engine, install, probe, require
from owned_motion import archive_inputs, build_ir
from check import PIN

TERRY = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
ACTIONS = (400, 410, 430, 440)
KEYS = ('x', 'y', 'a', 'b')
ROUTES = ('hold', 'tap', 'walk', 'turn', 'shortjump', *(key+'-'+distance for key in KEYS
                                   for distance in ('near', 'far', 'back', 'downback')))


def replace(text, key, value):
    require(text.count(key) == 1, 'native hook drift: '+key)
    return text.replace(key, value)


def test_source():
    src = probe()
    src = replace(src, '\t"math"\n', '')
    src = replace(src, 'c.stillLoading = false', 'c.stillLoading = false\n        q182Definitions(c)')
    src = replace(src, 'sys.replayFile.ibit[p0]', '''q182Active,q182Tick=true,tick
        q182Emit("input",q182Row{"subject":p0,"keys":[2]InputBits{ka,kd}})
        sys.replayFile.ibit[p0]''')
    src = replace(src, 'sys.globalCollision()', '''q182Pair("preCollision")
        sys.globalCollision()
        q182Pair("postCollision")''')
    return src[:src.index('        fmt.Printf("STEP ')] + '''
        q182Pair("end")
        tick++
    }
    route:=os.Getenv("Q182")
    key:=map[byte]InputBits{'x':IB_X,'y':IB_Y,'a':IB_A,'b':IB_B}[route[0]]
    forward,back:=IB_PR,IB_PL
    if p0==1 {forward,back=back,forward}
    // Do not touch the state machine, positions, power or clocks after birth.
    // Each experiment starts only after both roots are controllable.
    for tick<1000 && !(a.ctrl() && a.ss.no==0 && d.ctrl() && d.ss.no==0 && sys.roundState()==2) {step(0,0)}
    if tick==1000 {t.Fatal("no natural human handoff")}
    first:=tick
    q182Detail=true
    q182Tick=tick
    q182Emit("ready",q182Row{"subject":p0,"route":route})
    for tick<first+280 {
        offset:=tick-first
        var ka,kd InputBits
        if key!=0 && offset>=1 {
            if route[2:]=="far" {if offset<=28 {ka=back}} else if offset<=19 {ka=forward}
        }
        if route=="walk" && offset>=16 && offset<34 {ka=forward}
        if offset>=34 && offset<178 && (route!="tap" || offset==34) {ka=IB_PD}
        if route=="turn" || route=="shortjump" {
            if offset>=1 && offset<=19 {kd=back}
            if offset>=58 && (offset<=65 && route=="turn" || offset==58) {kd=back|IB_PU}
        }
        if key!=0 && offset==58 {ka|=key}
        if key!=0 && offset>=56 && offset<145 {
            if route[2:]=="back" {kd=forward}
            if route[2:]=="downback" {kd=forward|IB_PD}
        }
        step(ka,kd)
    }
}
''' + src[src.index('// Only the texture upload endpoint'):]


def instrument(out):
    def edit(name, edits):
        path = out/'src'/name
        text = path.read_text()
        for old, new in edits:
            text = replace(text, old, new)
        path.write_text(text)

    comp = out/'src/compiler.go'
    text = comp.read_text()
    assign = 'states[c.stateNo] = sbc'
    require(text.count(assign) == 2, 'CNS/ZSS compiler drift')
    for target, block in [('sbc.block', '&sbc.block'), ('c.block','c.block')]:
        old = f'{target}.ctrls = append({target}.ctrls, sctrl)'
        register = 'q182Sites[q182Location{'+block+',len('+target+'.ctrls)}]=c.block.persistentIndex'
        text = replace(text, old, register+'; '+old)
    comp.write_text(text.replace(assign, assign+'; q182Files[sbc]=filename'))
    edit('common.go', [
        ('func Random() int32 {', 'func Random() int32 {\n    before182:=sys.randseed'),
        ('\treturn sys.randseed\n}', '\tq182Rand(before182,sys.randseed)\n\treturn sys.randseed\n}')])
    post = 'crun.hitdef.finalizeParams(crun, nil)'
    bc = out/'src/bytecode.go'
    text = bc.read_text()
    i, j = text.index('func (sc hitDef) Run('), text.index('\ntype reversalDef')
    section = replace(text[i:j], 'crun.hitdef.reset(crun, nil)',
                      'crun.hitdef.reset(crun, nil);q182Schema("resetHD",crun)')
    section = replace(section, 'sc.runSub(c, &crun.hitdef, paramID, exp)',
                      'sc.runSub(c, &crun.hitdef, paramID, exp);if paramID==hitDef_attr {q182Schema("attrHD",crun)}')
    text = text[:i]+replace(section, post, 'q182Schema("parsedHD",crun);'+post+'; q182HD(crun)')+text[j:]
    i, j = text.index('func (b *StateBlock) Run('), text.index('type StateExpr BytecodeExp')
    key = 'for _, sc := range b.ctrls {'
    call = 'if sc.Run(c, ps) {'
    require(text[i:j].count(key) == text[i:j].count(call) == 2, 'state block dispatch drift')
    section = text[i:j].replace(key,'for idx182, sc := range b.ctrls {')
    bc.write_text(text[:i]+section.replace(call, 'q182Dispatch(b,idx182,c,sc); '+call)+text[j:])
    entry = 'func (sb *StateBytecode) run(c *Char) (changeState bool) {'
    edit('bytecode.go', [(entry, entry+'''
        if q182Root(c) {
            name:="body"
            if sb!=c.ss.sb {
                name=fmt.Sprintf("pre%d",c.minus)
                if c.gi().states[-10]==sb {name="pre+1"}
            }
            q182Snap(name,c)
            if name=="body" {defer q182Snap("postBody",c)} else {defer q182Snap("post"+name[3:],c)}
        }''')])
    hit = 'func (c *Char) hitResultCheck(getter *Char, proj *Projectile) (hitResult int32) {'
    edits = [
        ('\tcl.commandUpdate()', '\tcl.commandUpdate()\n    if q182Detail {q182Pair("command")}'),
        ('\t\tc.actionPrepare()', '\t\tc.actionPrepare(); q182Snap("prepared",c)'),
        ('\t\tc.actionRun()', '\t\tq182Actor=c; c.actionRun(); q182Snap("action",c); q182Actor=nil'),
        ('\t\tc.actionFinish()', '\t\tc.actionFinish(); q182Snap("finish",c)'),
        (hit, hit+'''
        if q182Root(c) && q182Root(getter) && proj==nil {
            defer func(){q182Emit("overlap",q182Row{"seat":c.playerNo,"id":c.id,
                "target":getter.id,"state":c.ss.no,"result":hitResult,"guard":getter.scf(SCF_guard)})}()
        }''')]
    for method, tag in [('stateChange1(no int32, pn int) bool','state'),
                        ('changeAnim(animNo int32, animPlayerNo int, spritePlayerNo int, ffx string)','anim'),
                        ('setCtrl(ctrl bool)','ctrl'), ('lifeSet(life int32)','life'),
                        ('setPower(pow int32)','power'), ('setFacing(f float32)','face')]:
        needle = 'func (c *Char) '+method+' {'
        edits.append((needle, needle+'\n    if q182Root(c) {defer q182Snap("'+tag+'",c)}'))
    edit('char.go', edits)
    (out/'src/q182_observer.go').write_bytes((HERE/'observe.go.in').read_bytes())
    (out/'src/q182_test.go').write_text(test_source())
    subprocess.run(['go', 'test', '-buildvcs=false', '-vet=off', '-c', '-o', 'Q182.test', './src'],
                   cwd=out, check=True)


def launch(out, definition, seat, route):
    env = dict(os.environ, SUBJECT=definition, CONTROL=definition, SLOT='1', SEAT=str(seat),
               NOEXTRA='0', Q182=route)
    path = out/f'{seat}-{route}.log'
    with path.open('xb') as stream:
        subprocess.run([str(out/'Q182.test'), '-test.run', '^TestBirth$', '-test.v'], cwd=out, env=env,
                       stdout=stream, stderr=subprocess.STDOUT, check=True)
    return path


def checksum(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def inventory(archives, character):
    matches = [p for p in archives.glob('*.zip') if checksum(p) == PACKS[character]]
    require(len(matches) == 1, 'missing or duplicate authorized ZIP '+PACKS[character])
    sources, air, missing, prov = archive_inputs(matches[0])
    require(not missing and prov['zipSha256'] == PACKS[character], 'incomplete source inventory')
    ir = build_ir(sources, air)
    common = prov['dependencies']['stcommon']
    wanted = (10, 11, 12, *ACTIONS)
    states = [dict(no=row['number'], file=row['file'], line=row['line'], header=row['entries'],
                   controllers=[dict(line=c['line'], site=i, kind=c['type'], entries=c['entries'])
                                for i,c in enumerate(row['controllers'])])
              for row in ir['states'] if row['number'] in wanted]
    entries = [dict(site=i, line=c['line'], file=row['file'], conditions=c['entries']) for row in ir['states']
               if row['number'] == -1 for i,c in enumerate(row['controllers']) if c['type'] == 'changestate'
               and any(k == 'value' and v.strip() in set(map(str, ACTIONS)) for k,v in c['entries'])]
    motions = [dict(anim=a['action'], loop=a['loop_start'], durations=[f['time'] for f in a['frames']])
               for a in ir['actions'] if a['action'] in (6, *wanted)]
    if character == 'Terry98':
        require(prov['zipSha256'] == TERRY and Path(common).name.lower() == 'common_kof.cns',
                'wrong Terry common owner')
        for n in (10, 11, 12):
            require(any(s['no'] == n and s['file'] == common for s in states), 'missing authored crouch')
    return dict(character=character, provenance=prov, states=states, motions=motions, entries=entries)


def collect(engine, archives, folder, character):
    folder.mkdir(mode=0o700)
    definition = install(archives, folder, character)
    copy_engine(engine, folder)
    instrument(folder)
    for route in ROUTES:
        for seat in (0, 1):
            path = launch(folder, definition, seat, route)
            # Keep exact stdout/stderr, including diagnostics, separate from the compared records.
            raw = path.read_bytes()
            packed = path.with_suffix('.log.gz')
            packed.write_bytes(gzip.compress(raw, compresslevel=2, mtime=0))
            require(gzip.decompress(packed.read_bytes()) == raw, 'raw log backup')
            path.unlink()
        print(folder.name, character, route, flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for k in ('engine','archives','out'):
        parser.add_argument('--'+k, type=Path, required=True)
    parser.add_argument('--control', action='store_true', help='CloneZero2000 observer control only')
    args = parser.parse_args()
    os.umask(0o077)
    engine, archives, out = [p.resolve() for p in (args.engine,args.archives,args.out)]
    require(not any(out.is_relative_to(x) for x in (engine,archives,ROOT)), 'private output directory required')
    character = 'CloneZero2000' if args.control else 'Terry98'
    source = inventory(archives, character)
    out.mkdir(mode=0o700)
    source.update(engine=PIN, version=1, go=subprocess.check_output(['go','version'], text=True).strip(),
                  tools={p.name:checksum(p) for p in (HERE/'collect.py', HERE/'observe.go.in')})
    (out/'source.json').write_text(json.dumps(source, sort_keys=True, indent=2))
    for name in ('run1','run2'):
        collect(engine, archives, out/name, character)
    from compare import compare
    compare(out)


if __name__ == '__main__':
    main()
