"""Private differential test of the selected own-root positive phase only."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
import json
import os
from pathlib import Path, PurePosixPath
import shutil
import struct
import subprocess
import sys
from zipfile import BadZipFile, ZipFile

from cases import ground_matrix, selection_cases, trial
from fixtures import ROOT, owned, paired_definitions, repository_samples

sys.path.insert(0, str(ROOT/'tools/MugenImporter'))
from mugen_importer.action_bank import compile_bank, encode, summary

HERE = Path(__file__).resolve().parent
COMMON = ('common.air', 'common.cmd', 'common.const', 'common1.cns.zss',
          'action.zss', 'demo.zss', 'dizzy.zss', 'functions.zss', 'guardbreak.zss',
          'score.zss', 'system.zss', 'tag.zss', 'training.zss')
# The exact 98 clean engine compiler, runtime and configuration inputs,
# normalizing text line endings only. No executable is accepted from a pack.
ENGINE_FILES = '60b9249b7936bc3a9fdc45800e8ba650de276fb7475d3a78c3a37496ff769ff9'


def build(engine, out):
    src = engine/'src'
    items = [engine/'go.mod', engine/'go.sum', *src.glob('*.go'), *(src/'resources').glob('*.ini'),
             *(src/'shaders').glob('*.glsl'), *(src/'shaders').glob('*.spv'), *(engine/'data'/k for k in COMMON)]
    data = {p.relative_to(engine).as_posix(): p.read_bytes() for p in items}
    receipt = ''
    for name, raw in sorted(data.items()):
        norm = raw if name.endswith('.spv') else raw.replace(b'\r\n', b'\n')
        receipt += sha256(norm).hexdigest() + '  ' + name + '\n'
    if sha256(receipt.encode()).hexdigest() != ENGINE_FILES:
        raise ValueError('unexpected engine source inventory')
    for name, raw in data.items():
        path = out/name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(raw)
    # The raw build omits platform output. The probe never requests a renderer.
    (out/'src/headless.go').write_text('''package main
func Logcat(s string) {}
func selectRenderer(string) (Renderer, FontRenderer) { panic("headless") }
''')
    shutil.copyfile(HERE/'action_phase_test.go', out/'src/action_phase_test.go')
    exe = out/'action.test'
    subprocess.run(['go', 'test', '-tags', 'raw', '-buildvcs=false', '-vet=off', '-c', '-o', exe, './src'],
                   cwd=out, check=True)
    return exe


def install(archive, root, definition, order):
    # The importer validates dependencies and ownership before this copy. Never
    # extract directory entries, archive links, scripts or executable content.
    with ZipFile(archive) as z:
        if sum(i.file_size for i in z.infolist()) > 512*1024*1024:
            raise ValueError('archive too large')
        for item in z.infolist():
            n = PurePosixPath(item.filename.replace('\\', '/'))
            if n.is_absolute() or '..' in n.parts or ':' in str(n):
                raise ValueError('unsafe archive name')
            if item.is_dir() or (item.filename not in order and
                    n.suffix.lower() not in ('.def', '.air', '.cmd', '.cns', '.sff', '.act', '.snd')):
                continue
            dest = root/n
            dest.parent.mkdir(parents=True, exist_ok=True)
            with dest.open('xb') as stream, z.open(item) as source:
                shutil.copyfileobj(source, stream)
    return root/PurePosixPath(definition.replace('\\', '/'))


def observe(engine, path, request, prefix):
    case = prefix.with_suffix('.input.json')
    trace = prefix.with_suffix('.native.jsonl')
    case.write_text(json.dumps(request))
    env = dict(os.environ, ACTION_DEF=path.relative_to(engine).as_posix(), ACTION_CASE=str(case), ACTION_OUT=str(trace))
    with prefix.with_suffix('.native.log').open('xb') as log:
        subprocess.run([engine/'action.test', '-test.run', '^TestSourceActionPhase$', '-test.timeout', '45s'], cwd=engine,
                       env=env, stdout=log, stderr=subprocess.STDOUT, check=True, timeout=55)
    with trace.open() as reader:
        profile = json.loads(next(reader))
        return profile, [json.loads(row) for row in reader]


def sample_cases(index):
    for face in (1, -1):
        if index == 0:
            yield dict(name='jab', state=73, facing=face,
                       tape=[dict(tickNo=t, hitPause=5-t, hit=1) for t in (3, 4)])
            yield dict(name='double', state=88, facing=face)
            yield dict(name='hold', state=77, facing=face,
                       tape=[dict(tickNo=t, commands=['holdfwd']) for t in range(10, 15)])
            yield dict(name='release', state=164, facing=face)
        elif index in (1, 2):
            yield dict(name='near', state=73, facing=face, gap=40.25, variableWrites={'3': 12})
            yield dict(name='far', state=73, facing=face, gap=120.75, variableWrites={'3': -8})
            yield dict(name='paused', state=73, facing=face, gap=62,
                       tape=[dict(tickNo=t, hitPause=6-t, hit=1) for t in (3, 4, 5)])
            yield dict(name='crouch', state=86, facing=face, previous=11)
            yield dict(name='air', state=87, facing=face)
            yield dict(name='random', state=90, facing=face)
            yield dict(name='false-barrier', state=91, facing=face)
            yield dict(name='inherit', state=94, facing=face, velocity=3.5, animation=401, control=False)
            yield dict(name='behind', state=73, facing=face, gap=-75.75)
            yield dict(name='subjects', state=95, facing=face)
            yield dict(name='attributes', state=97, facing=face)
            yield dict(name='zero-duration', state=98, facing=face, previous=11)
            yield dict(name='motion-repeat', state=98, facing=face, previous=11,
                       tape=[dict(tickNo=t, hitPause=6-t, hit=1) for t in (2, 3, 4, 5)])
            yield dict(name='guarded-early', state=99, facing=face, variableWrites={'9': 1},
                       tape=[dict(tickNo=1, commands=['jab'])])
            yield dict(name='guarded-fallback', state=99, facing=face)
            for contact, keep, retain in (('hit', 0, 1), ('hit', 1, 0), ('hit', 1, 1),
                                          ('guarded', 1, 1), ('reversed', 1, 1)):
                yield dict(name=f'carry-{contact}-{keep}-{retain}', state=102, facing=face, ticks=12,
                           variableWrites={'6': keep, '7': retain},
                           tape=[dict(tickNo=1, counts=dict(hits=5, uniqueHits=2, guards=1), **{contact: 1})])
            for counts, keep, active in ((0, 1, 1), (1, 0, 1), (1, 1, 1), (1, 1, 0)):
                yield dict(name=f'hitdef-{counts}-{keep}-{active}', state=110, facing=face, ticks=15,
                           variableWrites={'6': counts, '7': keep, '8': active},
                           tape=[dict(tickNo=3, counts=dict(hits=2, uniqueHits=1, guards=0), hit=1),
                                 dict(tickNo=5, hitPause=2), dict(tickNo=6, hitPause=1)])
            for offset, seek in enumerate((1, 2, 3, 2)):
                for element in (0, seek):
                    yield dict(name=f'zero-{offset}-{element}', state=101, ticks=12, facing=face,
                               variableWrites={'6': offset, '7': element},
                               tape=[dict(tickNo=3, hitPause=1)])
            for selector in (0, 1):
                yield dict(name='dynamic', state=96, facing=face, gap=54.5,
                           variables=[0]*6+[selector]+[0]*14+[3]+[0]*38, floats=[0]*7+[.75]+[0]*32,
                           tape=[dict(tickNo=t, hitPause=5-t, hit=1) for t in (3, 4)])
        elif index == 3:
            yield dict(name='slide', state=73, facing=face)
            for state in (813, 827):
                yield dict(name='aerial', state=state, facing=face, initialY=-16,
                           velocity=3, initialVy=-1.5, ticks=28)
        elif index == 4:
            for state in (108, 219, 317, 401, 702, 770):
                yield dict(name='routes', state=state, facing=face)
            yield dict(name='follow-up', state=317, facing=face, tape=[dict(tickNo=5, guarded=1)])
        else:
            yield dict(name='special', state=200, facing=face)
        if index > 2:
            continue
        yield dict(name='stand', state=0, facing=face, velocity=6)
        yield dict(name='crouch-in', state=10, facing=face, velocity=5)
        yield dict(name='crouch-out', state=12, facing=face, previous=11)
        yield dict(name='walk', state=20, facing=face, tape=[
            dict(tickNo=t, commands=['holdfwd'] if t < 5 else ['holdfwd', 'holdback'] if t < 9 else ['holdback'])
            for t in range(13)])
        yield dict(name='walk-turn', state=20, facing=face, gap=-80,
                   tape=[dict(tickNo=t, commands=['holdfwd']) for t in range(8)])
        yield dict(name='run', state=100, facing=face,
                   tape=[dict(tickNo=t, commands=['holdfwd']) for t in range(7)])
        yield dict(name='hop', state=105, facing=face)


def compare(exe, out, archive, trials, index, source, core, *, owner=None, probe=None):
    own = out/f'owner-{index}'
    own.mkdir()
    bank = compile_bank(archive, source, owner.get('definition') if owner else None)
    if owner and bank['multipleDefinitions'] and (
            owner.get('definition') != bank['definition'] or owner.get('definitionSource') != bank['definitionSource']):
        raise ValueError('multiple DEF members require the exact selected DEF path and digest')
    if owner and any(owner[k] != bank[k] for k in ('archive', 'commandSource', 'definitionSource', 'definition') if k in owner):
        raise ValueError('selection does not belong to this DEF or command source')
    digest = sha256(wire := encode(bank)).hexdigest()
    (own/'bank.json').write_bytes(wire)
    path = install(archive, exe.parent/'chars'/str(index), bank['definition'], bank['order'])
    # The Core receives no engine measurements. Use the authored standing
    # size for the other, stationary copy of this root.
    authored = bank['profile']
    front, back = [struct.unpack('<f', struct.pack('<I', n))[0] for n in authored['standing'][:2]]
    profile = dict(life=authored['life'], maxPower=authored['power'], front=max(front, -back), back=max(back, -front))
    observed, _ = observe(exe.parent, path, dict(ticks=0, facing=1), own/'profile')
    if authored != observed:
        raise AssertionError((index, 'source profile', authored, observed))
    if probe:
        totals = probe.run(own, bank, archive, source, profile, trials,
                           lambda q, prefix: observe(exe.parent, path, q, prefix)[1])
        issues = totals.pop('issues')
    else:
        totals, issues = direct(exe, core, own, path, index, digest, profile, trials)
    report = dict(**summary(bank), trials=totals['matched'] + totals['refused'], **totals, issues=issues,
                  bankSha256=digest, commandSource=bank['commandSource'], definitionSource=bank['definitionSource'])
    (own/'report.json').write_text(json.dumps(report, indent=2))
    print(f'owner-{index}', {k: v for k, v in report.items() if k not in
          ('issues', 'choices', 'archive', 'commandSource', 'definitionSource', 'bankSha256')}, flush=True)
    return report


def direct(exe, core, own, path, index, digest, profile, trials):
    cases = [trial(t, profile) for t in trials]
    if not cases:
        raise ValueError('no positive trials')
    (own/'cases.json').write_text(json.dumps(cases))
    subprocess.run(['dotnet', core, '--run', own/'bank.json', digest, own/'cases.json', own/'core.json'], check=True)
    actual = json.loads((own/'core.json').read_bytes())
    totals = Counter(matched=0, refused=0, comparedTicks=0, observedNeutral=0)
    issues = []
    for case_no, (q, result) in enumerate(zip(cases, actual, strict=True)):
        n = len(result['rows'])
        if q['name'] != result['name'] or n > q['ticks'] or (n < q['ticks']) != bool(result['refusal']):
            raise ValueError('trial length or identity')
        if result['refusal']:
            issues.append(dict(case=case_no, name=q['name'], prefix=n, reason=result['refusal']))
            totals['refused'] += 1
        if n == 0:
            continue
        # Compare the entire executed prefix, including ticks preceding an explicit
        # refusal. The engine never supplies a per-frame trajectory to the Core.
        _, expected = observe(exe.parent, path, {**q, 'ticks': n}, own/f'trial-{case_no}')
        for tick, (a, b) in enumerate(zip(result['rows'], expected, strict=True)):
            if a != b:
                diff = {k: [a.get(k), b.get(k)] for k in a.keys() | b.keys() if a.get(k) != b.get(k)}
                raise AssertionError((index, case_no, q['name'], tick, diff))
        totals['comparedTicks'] += n
        if not result['refusal']:
            totals['matched'] += 1
            if any(row['state'] in (0, 11) and row['ctrl'] for row in expected):
                totals['observedNeutral'] += 1
    return totals, issues


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('--engine', required=True, type=Path)
    parser.add_argument('--out', required=True, type=Path)
    parser.add_argument('--archives', type=Path)
    parser.add_argument('--live-source', type=Path, help='pinned Q294 checkout for physical input tests')
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--selections', type=Path)
    mode.add_argument('--physical', type=Path)
    mode.add_argument('--ground-matrix', action='store_true', help='survey the same physical inputs for each private ZIP')
    parser.add_argument('--strict', action='store_true')
    args = parser.parse_args()
    out = args.out.resolve()
    engine = args.engine.resolve()
    if out.is_relative_to(ROOT) or out.is_relative_to(engine) or out.exists():
        parser.error('use a fresh private directory outside the repository and engine')
    if args.live_source and out.is_relative_to(args.live_source.resolve()):
        parser.error('use a private directory outside the live source tree')
    if (args.physical or args.ground_matrix) and not args.live_source:
        parser.error('physical tests require --live-source')
    if bool(args.archives) != bool(args.selections or args.physical or args.ground_matrix):
        parser.error('use --archives together with --selections, --physical or --ground-matrix')
    trials = args.selections or args.physical
    owners = selection_cases(trials) if trials else []
    out.mkdir(mode=0o700, parents=True)
    probe = None
    if args.live_source:
        from physical import LiveProbe, sample_inputs
        probe = LiveProbe(args.live_source.resolve(), out/'probe')
    exe = build(engine, out/'native')
    subprocess.run(['dotnet', 'build', HERE/'ActionCheck', '-c', 'Release'], check=True)
    core = HERE/'ActionCheck/bin/Release/net8.0/ActionCheck.dll'
    samples = [*owned(out), *repository_samples(out)]
    reports = [compare(exe, out, archive, sample_cases(i), i, engine, core) for i, archive in enumerate(samples)]
    if any(r['refused'] for r in reports):
        raise ValueError('unexpected refusal in owned samples')
    subprocess.run(['dotnet', core, '--verify', out/'owner-1/bank.json', out/'owner-0/bank.json'], check=True)
    twin = paired_definitions(out/'paired.zip')
    paired, paths = [], []
    for i, folder in enumerate(('left', 'right'), len(samples)):
        bank = compile_bank(twin, engine, folder + '/actor.def')
        owner = {k: bank[k] for k in ('archive', 'commandSource', 'definition', 'definitionSource')}
        trials = [dict(name='shared-def', state=73, facing=face, gap=gap)
                  for face in (1, -1) for gap in (45.25, 95.5)]
        paired.append(compare(exe, out, twin, trials, i, engine, core, owner=owner))
        paths.append(out/f'owner-{i}/bank.json')
    if any(r['refused'] for r in paired):
        raise ValueError('unexpected refusal in sibling DEFs')
    subprocess.run(['dotnet', core, '--owners', *paths], check=True)
    physical = []
    if probe:
        for i, archive in enumerate(samples):
            physical.append(compare(exe, out, archive, sample_inputs(i), i + len(samples) + len(paired),
                                    engine, core, probe=probe))
        if any(r['refused'] for r in physical):
            raise ValueError('unexpected refusal in physical samples')
    selected = []
    if args.archives:
        by_hash = {sha256(a.read_bytes()).hexdigest(): a for a in sorted(args.archives.iterdir())
                   if a.is_file() and a.suffix.lower() == '.zip'}
        if not by_hash:
            parser.error('no private ZIPs found')
        first = len(samples) + len(paired) + len(physical)
        if args.ground_matrix:
            for i, (digest, archive) in enumerate(by_hash.items(), first):
                cases = list(ground_matrix())
                try:
                    result = compare(exe, out, archive, cases, i, engine, core, probe=probe)
                except (BadZipFile, ValueError, subprocess.CalledProcessError, subprocess.TimeoutExpired) as exc:
                    # Keep an unproved archive visible and continue with the next owner.
                    # Frame discrepancies are assertions and must fail the comparison.
                    result = dict(archive=digest, trials=len(cases), refused=len(cases), matched=0, comparedTicks=0,
                                  observedNeutral=0, liveContexts=0, issues=[dict(phase='owner', reason=str(exc))],
                                  globalEffectsLinked=False, battleAdmitted=False)
                    (out/f'owner-{i}/report.json').write_text(json.dumps(result, indent=2))
                    print(f'owner-{i} could not run, see private report', flush=True)
                selected.append(result)
        for i, owner in enumerate(owners, first):
            archive = by_hash[owner['archive']]
            selected.append(compare(exe, out, archive, owner['cases'], i, engine, core, owner=owner,
                                    probe=probe if args.physical else None))
    results = dict(samples=reports, paired=paired, physical=physical, selected=selected)
    (out/'summary.json').write_text(json.dumps(results, indent=2))
    if args.strict and any(r['refused'] for r in selected):
        raise SystemExit('at least one selected trial refused, see the private summary')


if __name__ == '__main__':
    main()
