"""Verify the offline native provenance, then project the real importer products.

All actor art, source, command labels, traces, sidecars and frame oracles remain
on D:. Only the return value of verify() is a publishable aggregate.
"""
from collections import Counter
from hashlib import sha256
from pathlib import Path, PurePosixPath
import argparse
import gzip
import json
import os
import struct
import subprocess
import sys
import zipfile

from observe import CASES, ROOT, guard, native
sys.path.insert(0, str(ROOT / 'tools/MugenImporter'))
import batch_blocker_matrix as matrix
from mugen_importer.combat import archive_inputs

TERRY = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
KRIZ = 'f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'
MENU = '885f7a8b9ca5452f87d47694450e2d297ba5e064eca3e245cd5a522420c7c14c'
SLOTS = {4: 'def-default', 1: '1', 2: '2', 12: '12'}


def require(test, why):
    if not test:
        raise ValueError(why)


def read(path):
    return json.loads(path.read_bytes())


def write(path, value):
    path.write_text(json.dumps(value, sort_keys=True, ensure_ascii=True, indent=2) + '\n',
                    encoding='utf-8', newline='\n')


def digest(data):
    return sha256(data).hexdigest()


def fingerprint(value):
    return digest(json.dumps(value, sort_keys=True, separators=(',', ':')).encode())


def provenance(work, archives, *, template='palette.go.in', extra=()):
    engine = work / 'build/probe'
    fp = read(engine / 'fingerprint.json')
    observed = fp['observedSources']
    require(fp['pin'] == native.PIN and fp['binary'] == digest((engine / 'Ikemen_Root.exe').read_bytes())
            and observed['selectFunctions'] == MENU, 'native observer fingerprint mismatch')
    for name, expected in observed.items():
        if name == 'selectFunctions':
            continue
        path = engine / ('external/script' if name.endswith('.lua') else 'src') / name
        require(digest(path.read_bytes()) == expected, 'observation source mismatch ' + name)
    require(digest(Path(__file__).with_name(template).read_bytes().replace(b'\r\n', b'\n'))
            == observed['q7.go'], 'stale observer')
    available = {digest(p.read_bytes()): p for p in archives.glob('*.zip')}
    staged = read(work / 'sources.json')
    for label, expected in [('Terry98', TERRY), ('Krizalid', KRIZ), *extra]:
        rec = staged[label]
        require(rec['archive'] == expected, 'wrong native archive')
        with zipfile.ZipFile(available[expected], metadata_encoding='gb18030' if label != 'Terry98' else None) as z:
            members = {i.filename.lower(): i for i in z.infolist() if not i.is_dir()}
            definition, = [i for i in members if i.endswith('.def')]
            require(digest(z.read(members[definition])) == rec['definition'] and
                    len(members) == rec['members'], 'wrong staged DEF or member count')
            destination = engine / 'chars' / label
            expected_files = set(rec['inputs'].values())
            require({p.relative_to(destination).as_posix() for p in destination.rglob('*') if p.is_file()}
                    == expected_files, 'staged corpus mismatch')
            for rel in expected_files:
                key = (PurePosixPath(definition).parent / rel).as_posix().lower()
                require((destination / rel).read_bytes() == z.read(members[key]), 'non-original native input')
    return available[TERRY], staged, fp


def launches(work, staged, fp, cases, *, right=50):
    """Pin stage geometry, all original launch inputs and every command-line override."""
    config = None
    for name, target in [('probe.ini', None), ('empty.def.in', 'stages/q7.def'),
                         ('round.def', 'data/round.def'), ('blank.def', 'data/blank.def')]:
        rel = 'tools/R19E/root_schedule/fixture/' + name
        blob = subprocess.check_output(['git', 'show', native.AUDIT + ':' + rel], cwd=ROOT)
        raw = (work / rel).read_bytes()
        require(raw.replace(b'\r\n', b'\n') == blob, 'changed native fixture')
        if target:
            require((work / 'build/probe' / target).read_bytes() == blob.replace(b'{right}', str(right).encode()),
                    'changed native stage or round')
        else:
            config = digest(raw + b'\r\n[Arcade]\r\nAI.RandomColor = 0\r\n')
    for name, options in cases.items():
        if isinstance(options, tuple):
            options = options[0]
        side = options.get('side', 1)
        actor, peer = options.get('actor', 'Terry98'), options.get('peer', 'Krizalid')
        chars = [staged[a]['entry'] for a in [actor, peer][::1 if side == 1 else -1]]
        life = options.get('peer_life', 1)
        values = [] if life is None else [f'-p{3 - side}.life', str(life)]
        argv = ['-p1', chars[0], '-p2', chars[1], *values, '-fight', 'data/round.def', '-config', 'probe.ini',
                '-s', 'stages/q7.def', '-time', str(options.get('seconds', 1)), '-rounds', '2',
                '-windowed', '-nojoy', '-nosound']
        if 'menu' in options:
            argv.extend(['-q7menu', str(options['menu']), '-q7seat', str(side)])
        if 'slot' in options:
            argv.extend([f'-p{side}.color', str(options['slot'])])
        keys = options.get('keys', [dict(Side=side, From=62, To=800, Keys=options.get('pose', 'x'))])
        require(read(work / name / 'run.json') == dict(argv=argv, side=side, replay=options.get('replay', False),
                binary=fp['binary'], config=config) and read(work / name / 'plan.json') == dict(
                Seed=options.get('seed', 191702), Round=options.get('rounds', 2), Stop=options.get('stop', 4),
                Aliases=staged[actor]['aliases'], Keys=keys), 'unexpected native launch or input ' + name)

def compile_products(output, archive):
    """Run the regular CLI including --load-resources. Its publication gate must stay closed."""
    guard(output)
    output.mkdir()
    write(output / 'policy.json', matrix.policy_for('Terry98', current=True))
    write(output / 'domain.json', matrix.domain_for('standard'))
    products = {}
    for slot, request in SLOTS.items():
        guard(output)
        directory = output / str(slot)
        cmd = [sys.executable, '-B', '-m', 'mugen_importer.combat', '--archive', archive,
               '--act-selection', request, '--source-domain', output / 'domain.json',
               '--policy', output / 'policy.json', '--fighter-id', 'Terry98', '--visual-id', 'terry98',
               '--load-resources', '--output', directory]
        subprocess.run(cmd, cwd=ROOT, check=True,
                       env=dict(os.environ, PYTHONPATH=str(ROOT / 'tools/MugenImporter')))
        report, fighter, binding = (read(directory / name) for name in
                                    ('import-report.json', 'fighter.json', 'binding.json'))
        require(report['status'] == 'incomplete' and report['zipSha256'] == TERRY and
                report['resourceExport'] == 'blocked-by-source' and not report['releaseAccepted'] and
                not (fighter['commands'] or fighter['moves'] or binding['moves']) and
                not (directory / 'source-object-plan.json').exists() and not (directory / 'visual').exists()
                and not report.get('sourceObjectPlan'), 'incomplete fighter published')
        phase = report['phaseCoverage']
        require(phase['locallyGenerated']['object'] == [185, 186, 187] and
                all(phase[k] == {'root': [], 'object': []} for k in ('dependencyClosed', 'finalLinked')),
                'whole-program accounting drift')
        sites = report['objectBirthProducts']
        require(len(sites) == 2 and all(p['birthDependencyClosed'] and not p['finalLinked'] for p in sites)
                and [(p['ownerState'], p['entryState'], p['element'], p['tick']) for p in sites]
                == [(181, 185, 5, 32), (183, 186, 8, 50)], 'site closure drift')
        require(sites[0]['palette'] == sites[1]['palette'] and sites[0]['clips'] == sites[1]['clips'],
                'inconsistent local resources')
        pal = sites[0]['palette']
        source, _, missing, _ = archive_inputs(archive, act_request=request)
        act = source.act_selection
        require(not missing and slot == act.slot and len(act.contents) == 768 and
                all(pal[k] == v for k, v in act.receipt().items()) and
                pal['sffSha256'] == digest(source.sprite_source[1]), 'unverified archive member')
        table = b''.join(act.contents[i:i+3] + bytes([0 if i == 765 else 255]) for i in range(765, -1, -3))
        rgba = digest(table)
        require(len(pal['sprites']) == 9 and all(s['bank'] == 0 and s['paletteRgbaSha256'] == rgba
                                                 for s in pal['sprites']), 'ACT / decoded bank mismatch')
        # Pass only the real generated programs, with no synthetic root move.
        plan = dict(schemaVersion=2, fighterId=fighter['fighterId'], definitions=[p['definition'] for p in sites],
                    spawnRules=[p['rule'] for p in sites], commandRoutes=[])
        write(directory / 'unlinked.json', plan)
        products[slot] = (sites, rgba, fingerprint(plan))
    return products


def frames(folder, name, staged, fp):
    options, slot, entry = CASES[name]
    side, seed = options.get('side', 1), options.get('seed', 191702)
    plan = read(folder / 'plan.json')
    run = read(folder / 'run.json')
    # The game rewrites its config on shutdown. Verify the actual launch digest.
    initial = (folder.parent / 'tools/R19E/root_schedule/fixture/probe.ini').read_bytes()
    initial += b'\r\n[Arcade]\r\nAI.RandomColor = 0\r\n'
    a, b = [staged[k]['entry'] for k in ('Terry98', 'Krizalid')][::1 if side == 1 else -1]
    argv = ['-p1', a, '-p2', b, f'-p{3-side}.life', '1', '-fight', 'data/round.def',
            '-config', 'probe.ini', '-s', 'stages/q7.def', '-time', '1', '-rounds', '2',
            '-windowed', '-nojoy', '-nosound']
    if 'menu' in options:
        argv.extend(['-q7menu', str(options['menu']), '-q7seat', str(side)])
    if 'slot' in options:
        argv.extend([f'-p{side}.color', str(options['slot'])])
    replay = options.get('replay', False)
    require(plan == dict(Seed=seed, Round=options.get('rounds', 2), Stop=4, Aliases=staged['Terry98']['aliases'],
                         Keys=[dict(Side=side, From=62, To=800, Keys=options.get('pose', 'x'))]) and
            run == dict(argv=argv, side=side, replay=replay, binary=fp['binary'],
                        config=digest(initial)), 'command/selection drift ' + name)
    rows = [json.loads(line) for line in gzip.open(folder / 'trace.gz')]
    header, = [r for r in rows if 'loads' in r]
    require((header['controller'], header['seed'], header['pal'], header['ver']) ==
            (side - 1, seed, slot, [1, 0]), 'wrong native seat/selection')
    defs = {r[2]: (r[1], r[3], r[4]) for r in header['loads'] if r[0] == 'def'}
    for n, line in [(181, 154), (183, 427), (185, 689), (186, 707), (187, 725)]:
        require(defs[n][:2] == ('ST', line), 'native definition source mismatch')
    def select(key):
        return [r for r in rows if r.get('q7') == key]
    steps = select('step')
    require([s['tick'] for s in steps] == list(range(len(steps))), 'non-contiguous native clock')
    views = [s['view'] for s in steps]
    cuts, restores = select('save'), select('restore')
    require(len(cuts) == len(restores) == (3 if replay else 0), 'native rollback count')
    ignored = set()
    for i, (before, after) in enumerate(zip(cuts, restores)):
        t = before['tick']
        require(before['cut'] == after['cut'] == i and after['tick'] == t + 4 and
                len(views[t+5:t+9]) == 4 and views[t+1:t+5] == views[t+5:t+9], 'native replay divergence')
        view = views[t]
        require((i == 0 and 'helper' not in view and view['time'] == (31 if entry == 185 else 49)) or
                (i == 1 and view['helper']['time'] == 5 and view['helper']['state'] == entry) or
                (i == 2 and view['helper']['time'] == 2 and view['helper']['state'] == 187), 'wrong native cut')
        ignored.update(range(t + 1, t + 5))
    canonical = [v for t, v in enumerate(views) if t not in ignored]
    require(len(canonical) == (343 if name == 'bad13' else 938) and all(v['slot'] == slot for v in views),
            'native frame or palette drift')
    return side, select('round'), select('birth'), canonical, defs, len(cuts)


def bits(value):
    return struct.unpack('<I', struct.pack('<f', value))[0] if value else 0


def verify(work, archives, output):
    archive, staged, fp = provenance(work, archives)
    launches(work, staged, fp, CASES)
    products = compile_products(output, archive)
    manifests, cases, canonical, streams = {}, [], {}, []
    for slot, (sites, rgba, plan_hash) in products.items():
        pal = sites[0]['palette']
        manifests[str(slot)] = dict(act=pal['actSha256'], sff=pal['sffSha256'], table=rgba,
                                    sprites=fingerprint(pal['sprites']), program=plan_hash)
    require(manifests['4']['act'] == manifests['1']['act'] and manifests['4']['program'] != manifests['1']['program']
            and len({p['sprites'] for p in manifests.values()}) == 3, 'slot identity or decoded color collision')
    for name, (options, slot, entry) in CASES.items():
        side, rounds, births, views, defs, cuts = frames(work / name, name, staged, fp)
        sites, rgba, _ = products[slot]
        canonical[name] = fingerprint(views)
        destination = 231 + slot - 1
        palette = dict(slot=slot, dst=destination, drawPal=[1, slot], base=destination,
                       key0=destination, key9000=destination, logical=destination,
                       owner=True, fx=False, time=0, rgba=rgba)
        require(rounds == [dict(q7='round', round=i+1, existed=i, children=0, palette=palette)
                           for i in range(options.get('rounds', 2))] and
                not any('helper' in v for v in views if v['round'] == 2), 'stale round/selection')
        if len(rounds) > 1:
            next_view = next(v for v in views if v['round'] == 2)
            require(next_view['state'] == 5900 and next_view['time'] == 1, 'wrong next round initialization')
        lane = 'menu' if 'menu' in options else 'quick'
        summary = dict(case=name, seat=side, entry=lane, request=options.get('menu', options.get('slot', 'omitted')),
                       slot=slot, rounds=len(rounds), nativeRestores=cuts, steps=len(views),
                       birth=entry, draws=0, digest=canonical[name])
        cases.append(summary)
        active = [j for j, v in enumerate(views) if 'helper' in v]
        if entry is None:
            require(not active and not births, 'negative case created a helper')
            if name == 'negative':
                branch = [v for v in views if v['state'] == 184]
                require([v['time'] for v in branch] == list(range(1, 413)) and
                        all(v['anim'] == 184 for v in branch), 'non-creator winner branch not reached')
                write(output / 'negative.json', dict(slot=slot, owner=184, animation=184, ticks=len(branch)))
            continue
        p, = [p for p in sites if p['entryState'] == entry]
        owner, first = p['ownerState'], births[0]
        require(len(births) == (2 if cuts else 1) and
                all({k: v for k, v in b.items() if k != 'tick'} ==
                    {k: v for k, v in first.items() if k != 'tick'} for b in births), 'replayed birth drift')
        require(first['parent'] == first['helper'] == palette and first['copied'] and
                first['keyctrl'] == [False, False, False, True] and
                (first['state'], first['child'], first['id'], first['element'], first['time']) ==
                (owner, entry, p['definition']['sourceId'], p['element'], p['tick']) and
                defs[owner][2][p['rule']['controllerSite']] == 'ST@' + str(p['site']['controllerLine']),
                'controller site / birth mismatch')
        facing = 1 if side == 1 else -1
        x, y, z = first['root']
        require(z == 0 and first['facing'] == facing and
                first['pos'] == [x + facing * p['offset'][0], y + p['offset'][1], 0] and
                active == list(range(first['tick'], sum(v['round'] == 1 for v in views))),
                'birth basis, newborn timing or lifetime drift')
        require(views[active[0]-1]['time'] == p['tick'] and views[active[0]-1]['state'] == owner and
                views[active[0]-1]['anim'] == p['animation'], 'creator AIR clock drift')
        prefix = views[active[0] - p['tick']:active[0]]
        require([v['time'] for v in prefix] == list(range(1, p['tick']+1)) and
                all(v['state'] == owner and v['anim'] == p['animation'] and v['pos'] == first['root']
                    and v['vel'] == [0, 0, 0] and v['facing'] == facing and 'helper' not in v for v in prefix),
                'nonstationary root or earlier spawn')
        summary.update(owner=owner, animation=p['animation'], birthTick=p['tick'])
        draws, samples = set(), []
        counts = Counter()
        for j in active:
            h = views[j]['helper']
            counts[h['state']] += 1
            require(h['independent'] and h['palette'] == palette and not h['buffered'] and
                    h['time'] == counts[h['state']] and h['rgba'] == rgba and h['draw'][2] == 0,
                    'draw palette or state clock drift')
            draws.add(tuple(h['draw'][:2]))
            px, py, _ = h['pos']
            vx, vy, _ = h['vel']
            samples.append([h['state'], h['time'], h['anim'], *h['draw'][:2],
                            bits(px), bits(-py), bits(vx * facing), bits(-vy)])
        require(draws == {(s['group'], s['image']) for s in p['palette']['sprites']} and
                counts == ({185: 81, 187: 299} if entry == 185 else {186: 95, 187: 267})
                and [r[0] for r in samples] == [entry] * counts[entry] + [187] * counts[187],
                'unmatched AIR or wrong state transition')
        summary.update(draws=len(samples), landing=counts[entry]+1, landed=counts[187])
        # The caller supplies the selected branch and initial stationary pose.
        # The generated AIR clock determines the site and tick independently.
        streams.append(dict(case=name, slot=slot, seat=side-1, owner=prefix[0]['state'],
                            animation=prefix[0]['anim'], root=[x, -y, facing], ticks=len(samples)))
        write(output / (name + '.expected.json'), samples)
    require(canonical['default'] == canonical['replay'], 'full delayed rollback diverges from uninterrupted run')
    write(output / 'streams.json', streams)
    return dict(engine=fp['pin'], audit=native.AUDIT, binary=fp['binary'], observer=fingerprint(fp['observedSources']),
                menuFunctions=MENU, archive=TERRY, peer=KRIZ, definition=staged['Terry98']['definition'],
                paletteSlots=manifests, cases=cases, nativeRestores=sum(row['nativeRestores'] for row in cases),
                draws=sum(row['draws'] for row in cases))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--work', required=True, type=Path)
    parser.add_argument('--archives', required=True, type=Path)
    parser.add_argument('--output', required=True, type=Path)
    args = parser.parse_args()
    result = verify(args.work.resolve(), args.archives.resolve(), args.output.resolve())
    write(args.output / 'native.json', result)
    print(len(result['cases']), 'matches,', result['draws'], 'draws,', result['nativeRestores'], 'restores')
