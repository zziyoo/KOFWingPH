"""Build a pinned, offline Ikemen observer and run original DEF matches on D:."""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path[:0] = [str(ROOT / 'tools/R19E/literal_dispatch'), str(ROOT / 'tools/R19E')]
import native


def guard(work):
    if work.resolve().drive.lower() != 'd:' or shutil.disk_usage('D:/').free < 3 * 1024**3 + 128 * 1024**2:
        raise ValueError('use private D: storage with a 3 GiB reserve')


def replace(path, old, new):
    content = path.read_text(encoding='utf-8')
    native.require(content.count(old) == 1, 'unexpected pinned code')
    path.write_text(content.replace(old, new), encoding='utf-8', newline='\n')


def prepare(work, repo, libs, extra=None):
    guard(work)
    tool = native.source(work)
    helper = tool.parent / 'five_case/prepare.py'
    helper.parent.mkdir()
    helper.write_bytes(subprocess.check_output(
        ['git', 'show', native.AUDIT + ':tools/R19E/five_case/prepare.py'], cwd=ROOT))
    sys.path.insert(0, str(tool))
    import instrument
    old = instrument.instrument

    def add_observation(engine):
        observed = old(engine)
        src = engine / 'src'
        probe = src / 'root_probe.go'
        replace(probe, 'if err := auditEncoder.Encode(x);',
                'if r, ok := x.(map[string]any); !ok || (r["q7"] == nil && r["loads"] == nil) { return }\n'
                '\tif err := auditEncoder.Encode(x);')
        replace(probe, 'auditOpen = false', 'auditOpen = false\n\tq7Frame(sys.chars[watched][0])')
        replace(src / 'char.go', '\th.actionPrepare()', '\tq7Birth(c,h,st)\n\th.actionPrepare()')
        replace(src / 'system.go', '\t}\n\n\t// Place characters in state 5900',
                '\t\tq7Reset(p[0])\n\t}\n\n\t// Place characters in state 5900')
        (src / 'q7.go').write_bytes((HERE / 'palette.go.in').read_bytes().replace(b'\r\n', b'\n'))
        if extra:
            extra(engine, observed)
        for name in ('root_probe.go', 'char.go', 'system.go', 'q7.go'):
            observed[name] = instrument.sha(src / name)
        # Quick VS does not load the character select menu. Call the original Lua functions
        # on getCharInfo from addChar only when this case requests the menu entry.
        lua = engine / 'external/script'
        menu = (lua / 'start.lua').read_text(encoding='utf-8')

        def function(name):
            at = menu.index('function start.' + name + '(')
            return menu[at:menu.index('\nend', at) + 4] + '\n'

        selection = ''.join(function(name) for name in
                            ('f_getCharData', 'f_setAssignedPal', 'f_keyPalMap', 'f_selectPal'))
        observed['selectFunctions'] = sha256(selection.encode()).hexdigest()
        anchor = '\t\tselectChar(v.player, charRef, v.pal)'
        bridge = """if flags['-q7menu'] and v.num == tonumber(flags['-q7seat']) then
            local start = {p = {{t_selected = {}}, {t_selected = {}}}}
            local ch = getCharInfo(charRef)
            main.t_selChars[charRef + 1] = ch
            assert(#ch.pal == 12 and #ch.pal_defaults == 1 and ch.pal_defaults[1] == 4)
            assert(not main.rotationChars and not gameOption('Arcade.AI.RandomColor'))
            """ + selection + """
            assert(start.f_selectPal(charRef) == 4)
            for n=1,12 do assert(start.f_selectPal(charRef,n) == n) end
            start.p[1].t_selected = {{ref=charRef,pal=4}}
            assert(start.f_selectPal(charRef,4) == 5)
            start.p[1].t_selected = {}
            v.pal = start.f_selectPal(charRef,tonumber(flags['-q7menu']))
        end
"""
        replace(lua / 'main.lua', anchor, bridge + anchor)
        observed['main.lua'] = instrument.sha(lua / 'main.lua')
        return observed

    instrument.instrument = add_observation
    instrument.build(repo, libs, work / 'build/probe')
    sys.path[:0] = [str(tool.parent / 'five_case')]
    import prepare as sources
    sources.ROOT = ROOT
    import sample
    return sources, sample


def stage(work, repo, libs, archives, extra=None, *, right=50):
    sources, sample = prepare(work, repo, libs, extra)
    guard(work)
    engine = work / 'build/probe'
    available = {sample.sha(p): p for p in archives.glob('*.zip')}
    inputs = {}
    for label, sha, definition, _, rec in sources.inventory():
        inputs[label] = sample.stage_case(engine, label, available[sha], sha, definition, rec)
    for name in ('round.def', 'blank.def'):
        sample.write_bytes(engine / 'data' / name, sample.fixed_text(name).encode('ascii'))
    sample.write_bytes(engine / 'stages/q7.def', sample.fixed_text('empty.def.in').format(right=right).encode('ascii'))
    sample.write_bytes(work / 'sources.json', json.dumps(inputs).encode('ascii'))


def match(work, name, *, side=1, menu=None, slot=None, pose='x', seed=191702, replay=False, rounds=2,
          actor='Terry98', peer='Krizalid', stop=4, keys=None, seconds=1, peer_life=1):
    guard(work)
    folder = work / name
    folder.mkdir()
    engine = work / 'build/probe'
    sources = json.loads((work / 'sources.json').read_bytes())
    fingerprint = json.loads((engine / 'fingerprint.json').read_bytes())
    exe = engine / 'Ikemen_Root.exe'
    native.require(fingerprint['pin'] == native.PIN and
                   sha256(exe.read_bytes()).hexdigest() == fingerprint['binary'], 'binary mismatch')
    config = work / 'tools/R19E/root_schedule/fixture/probe.ini'
    shutil.copyfile(config, folder / 'probe.ini')
    with (folder / 'probe.ini').open('a', encoding='ascii') as fp:
        fp.write('\n[Arcade]\nAI.RandomColor = 0\n')
    if keys is None:
        keys = [dict(Side=side, From=62, To=800, Keys=pose)]
    plan = dict(Seed=seed, Round=rounds, Stop=stop, Aliases=sources[actor]['aliases'], Keys=keys)
    (folder / 'plan.json').write_text(json.dumps(plan), encoding='ascii')
    a, b = [sources[label]['entry'] for label in (actor, peer)][::1 if side == 1 else -1]
    overrides = [] if peer_life is None else [f'-p{3-side}.life', str(peer_life)]
    cmd = [exe, '-p1', a, '-p2', b, *overrides, '-fight', 'data/round.def',
           '-config', folder / 'probe.ini', '-s', 'stages/q7.def', '-time', str(seconds), '-rounds', '2',
           '-windowed', '-nojoy', '-nosound']
    if menu is not None:
        cmd.extend(['-q7menu', str(menu), '-q7seat', str(side)])
    if slot is not None:
        cmd.extend([f'-p{side}.color', str(slot)])
    env = dict(os.environ, ROOT_PLAN=str(folder / 'plan.json'), ROOT_TRACE=str(folder / 'trace.gz'),
               ROOT_SIDE=str(side), Q7_REPLAY='1' if replay else '', SDL_AUDIODRIVER='dummy',
               PATH=str(engine / 'lib') + os.pathsep + os.environ['PATH'])
    command = [str(x) for x in cmd[1:]]
    command[command.index('-config') + 1] = 'probe.ini'
    (folder / 'run.json').write_text(json.dumps(dict(argv=command, side=side, replay=replay,
        binary=fingerprint['binary'], config=sha256((folder / 'probe.ini').read_bytes()).hexdigest())), encoding='ascii')
    with (folder / 'console.log').open('xb') as log:
        subprocess.run(cmd, cwd=engine, env=env, timeout=240, stdout=log, stderr=subprocess.STDOUT,
                       creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0), check=True)
    print(name, flush=True)


# The third column is the observed StateDef expectation, not a forced entry.
# Quick VS time-outs use the normal winner controller and source RNG.
CASES = {
    'default': (dict(menu='default'), 4, 186),
    'replay': (dict(menu='default', replay=True), 4, 186),
    'p1other': (dict(menu='default', seed=191703, replay=True), 4, 185),
    'p2def': (dict(side=2, menu='default', seed=191703, replay=True), 4, 185),
    'p1slot2': (dict(menu=2, replay=True), 2, 186),
    'p2slot2': (dict(side=2, menu=2, seed=191703, replay=True), 2, 185),
    'p2other': (dict(side=2, menu=2, pose='b', seed=191705, replay=True), 2, 186),
    'quick1': (dict(), 1, 186),
    'quick1p2': (dict(side=2, seed=191703, replay=True), 1, 185),
    'quick12': (dict(slot=12, pose='a', seed=191704, replay=True), 12, 186),
    'quick12p2': (dict(side=2, slot=12, seed=191703, replay=True), 12, 185),
    'negative': (dict(side=2, menu=2, pose='y'), 2, None),
    'bad13': (dict(slot=13, rounds=1), 1, None),
}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--work', type=Path, required=True)
    parser.add_argument('--engine', type=Path, required=True)
    parser.add_argument('--libs', type=Path, required=True)
    parser.add_argument('--archives', type=Path, required=True)
    parser.add_argument('--case', choices=CASES, help='run one case after --build-only')
    parser.add_argument('--build-only', action='store_true')
    args = parser.parse_args()
    base = args.work.resolve()
    guard(base)
    if not args.case:
        base.mkdir()
        stage(base, args.engine.resolve(), args.libs.resolve(), args.archives.resolve())
    if not args.build_only:
        for name in ([args.case] if args.case else CASES):
            match(base, name, **CASES[name][0])
