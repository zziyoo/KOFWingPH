"""Validate native captures and publish only numeric measurements and source coordinates."""
import argparse
from collections import Counter, defaultdict
import csv
from hashlib import sha256
import json
from pathlib import Path
import re
import zipfile

from catalog import Catalog, pack
from instrument import BINARY, HERE, PIN, private, sha
from record import Recorder
from routes import follow
from sample import ALIASES, FIXTURE, LABELS, fixed_text, frames, inventory, plans, read, write_bytes


def fingerprint(path, sources, archives):
    proof = read(path / 'fingerprint.json')
    if proof['pin'] != PIN or proof['binary'] != sha(path / BINARY):
        raise ValueError('unexpected runtime')
    for key, folder in [('observedSources', 'src'), ('dll', 'lib')]:
        for name, digest in proof[key].items():
            if sha(path / folder / name) != digest:
                raise ValueError('local runtime changed')
    proof['fixture'] = {}
    for entry in FIXTURE.iterdir():
        if entry.is_symlink() or not entry.is_file():
            continue
        raw = fixed_text(entry.name).encode('ascii')
        proof['fixture'][entry.name] = sha256(raw).hexdigest()
        if entry.suffix in ('.ini', '.in'):
            continue
        folder = 'data' if entry.name in ('round.def', 'blank.def') else 'chars/control'
        if (path / folder / entry.name).read_bytes() != raw:
            raise ValueError('active fixture differs from source')
    proof['common'] = {key: sha(path / 'data' / name) for name, key in ALIASES.items()
                       if name.endswith('.zss')}
    for suffix in ('cmd', 'air', 'const'):
        proof['common'][suffix] = sha(path / 'data' / ('common.' + suffix))
    zips = {sha(p): p for p in archives.iterdir() if p.suffix.lower() == '.zip'
            and not p.is_symlink() and p.is_file()}
    for label, digest, definition, _, record in inventory():
        local = sources[label]
        if (local['archive'], local['definition']) != (digest, definition):
            raise ValueError(f'{label}: input mismatch')
        with zipfile.ZipFile(zips[digest], metadata_encoding='gb18030' if record else None) as archive:
            db = {name.partition('/')[2].lower(): name for name in archive.namelist()}
            for name in set(local['inputs'].values()):
                if (path / 'chars' / label / name).read_bytes() != archive.read(db[name.lower()]):
                    raise ValueError(f'{label}: staged member differs from pinned ZIP')
    return proof


def check_frame(name, f, row, plan):
    if f != row['begin'] or row['end'] != f:
        raise ValueError(f'{name}: incomplete frame sequence')
    expected = [''.join(k['Keys'] for k in plan['Keys'] if k['Side'] == side and
                        k['From'] <= row['t'] <= k['To']) for side in (1, 2)]
    if row['input'] != expected:
        raise ValueError(f'{name} frame {f}: unverified physical input')


def check_reset(row, meta):
    steps = row.get('resets') or []
    for start in range(0, len(steps), 3):
        before, cleared, restored = steps[start:start + 3]
        if [before[0], cleared[0], restored[0]] != ['before', 'cleared', 'ready']:
            raise ValueError('unexpected reset order')
        for index, kind in [(1, 'int'), (2, 'float')]:
            retained = {slot: val for slot, val in before[index].items() if int(slot) >= meta[kind]}
            if retained != cleared[index]:
                raise ValueError('observed range clear disagrees with effective persist index')


def windows(plan, side):
    return pack(f"{k['From']}-{k['To']}/{k['Keys']}" for k in plan['Keys'] if k['Side'] == side)


def compiler_identity(meta):
    # ST and ST0 have the same natural rank. Preserve file order per run and
    # compare every accepted CNS header and its ordered list of control sites.
    files = [line[1] for line in meta['loads'] if line[0] == 'file']
    definitions = sorted((line for line in meta['loads'] if line[0] == 'def'), key=lambda x: x[2])
    digest = sha256(json.dumps(definitions, separators=(',', ':')).encode('ascii')).hexdigest()
    if files[:2] == ['ST0', 'ST']:
        files[:2] = ['ST', 'ST0']
    return dict(meta, loads=(files, digest))


def warnings(folder):
    text = (folder / 'console.log').read_text(encoding='utf-8', errors='replace')
    labels = Counter()
    for line in text.splitlines():
        if line.startswith('WARNING:'):
            category = next((category for term, category in [
                ('missing sprite', 'sprite'), ('duplicate sprite', 'sprite-key'),
                ('duplicate action', 'action-key'), ('compatibility:', 'command'),
                ('unknown state controller parameter', 'parameter'), ('duplicate', 'duplicate')]
                if term in line.lower()), 'other')
            labels[category] += 1
    return pack(f'{key}={n}' for key, n in sorted(labels.items()))


def one(name, plan, source, engine, raw, recorder, prefixes):
    folder = raw / name
    trace = folder / 'trace.ndjson.gz'
    if read(folder / 'plan.json') != dict(plan, Aliases=source['aliases']):
        raise ValueError(f'{name}: scenario mismatch')
    stage = engine / f"stages/gap{plan['Gap']}.def"
    if stage.read_bytes() != fixed_text('empty.def.in').format(right=plan['Gap'] - 60).encode('ascii'):
        raise ValueError(f'{name}: different stage')
    before_count = recorder.counts.copy()
    prepared = {}
    intro = []
    active = []
    seen_rounds = {}
    resets = 0
    for f, (meta, row) in enumerate(frames(trace)):
        if f == 0:
            standard = dict(recorder.catalog.meta, pal=plan['Pal'])
            observed = compiler_identity(meta)
            if observed != compiler_identity(standard) or meta['seed'] != plan['Seed'] or meta['controller'] != 0:
                raise ValueError(f'{name}: unexpected compiler, CPU, palette or random seed')
        check_frame(name, f, row, plan)
        check_reset(row, meta)
        resets += len(row.get('resets') or []) // 3
        if row['t'] == 0:
            if row['pre'][0][1] != 2:
                raise ValueError('invalid origin')
            seen_rounds[row['round']] = f
        if row['t'] >= 0 and row['t'] != f - seen_rounds[row['round']]:
            raise ValueError('nonconsecutive active ticks')
        record, prepared = recorder.observe(name, row, prepared)
        if not seen_rounds:
            intro.append(record)
        else:
            active.append(record)
    if (row['round'], row['t']) != (plan['Round'], plan['Stop']) or resets != plan['Round']:
        raise ValueError(f'{name}: missing end or reset')
    # Only reuse a first-round intro when *every public column* other than run matches.
    # All event-level tables and counters still include every sampled tick.
    signature = sha256(json.dumps([list(rec.values())[1:] for rec in intro], separators=(',', ':')).encode()).hexdigest()
    alias = prefixes.setdefault(signature, name)
    if name == alias:
        recorder.tables['intro-' + name[0]].extend(intro)
    recorder.tables['frames-' + name[0]].extend(active)
    change_count = sum(1 for r in recorder.tables['changes'] if r['run'] == name)
    recorder.tables['runs'].append(dict(run=name, case=name[0], seed=meta['seed'], pal=meta['pal'], gap=plan['Gap'],
                                        p1=windows(plan, 1), p2=windows(plan, 2), intro=alias,
                                        t0=pack(seen_rounds.values()), last=row['t'], changes=change_count,
                                        **{k: recorder.counts[k] - before_count[k] for k in
                                           ('frames', 'pause', 'hitpause', 'shake', 'repeat')},
                                        load=pack(line[1] for line in meta['loads'] if line[0] == 'file'),
                                        compiled=observed['loads'][1], warnings=warnings(folder), sha256=sha(trace)))


def csv_file(path, rows):
    with path.open('x', encoding='ascii', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]), lineterminator='\n')
        writer.writeheader()
        writer.writerows(rows)


def export(engine, raw, archives, baseline, target):
    sources = read(engine / 'local.json')
    proof = fingerprint(engine, sources, archives)
    tables = defaultdict(list)
    base_rows = read(baseline)
    scenario = plans()
    for code, label in LABELS.items():
        case = {name: plan for name, plan in scenario.items() if name[0] == code}
        trace = raw / next(iter(case)) / 'trace.ndjson.gz'
        meta, _ = next(frames(trace))
        catalog = Catalog(code, sources[label], meta, engine)
        recorder = Recorder(catalog)
        prefixes = {}
        for name, plan in case.items():
            one(name, plan, sources[label], engine, raw, recorder, prefixes)
        recorder.finish()
        tables['sources'].append(dict(**catalog.identity(sources[label]), hpOption=meta['hpOption']))
        by_site = dict(recorder.site_totals())
        for key, row in catalog.rows():
            if key == 'order':
                row.update(by_site[row['site']])
            tables[key].append(row)
        for key, records in recorder.tables.items():
            tables[key].extend(records)
        for row in base_rows:
            if row['case'] != code:
                continue
            number = row['state']
            hits = [e for e in recorder.tables['changes'] if e['to'] == number]
            if not hits:
                raise ValueError(f'{label}: no live selection for {number}')
            tables['candidates'].append(dict(**row, **catalog.edges(number),
                                             inRuns=len({e['run'] for e in hits}),
                                             observedIn=pack(sorted({e['site'] for e in hits})),
                                             **follow(code, number, recorder.tables)))
        print(label, len(case), dict(recorder.counts), flush=True)
    target.mkdir(parents=True, exist_ok=False)
    for key, rows in tables.items():
        if rows:
            csv_file(target / f'{key}.csv', rows)
    proof['base'] = '2c7fe75091d15c65c2b991f2fad07c35586ed7b7'
    proof['experiment'] = '4b58c8fc3105006289fe743c54b32a7008195f52'
    proof['trials'] = len(tables['runs'])
    proof['ticks'] = sum(row['frames'] for row in tables['runs'])
    proof['tables'] = {key: {'rows': len(rows), 'sha256': sha(target / f'{key}.csv')}
                       for key, rows in tables.items() if rows}
    write_bytes(target / 'manifest.json', (json.dumps(proof, sort_keys=True, indent=2) + '\n').encode('ascii'))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ('engine', 'raw', 'archives', 'baseline', 'target'):
        parser.add_argument('--' + option, required=True, type=Path)
    args = parser.parse_args()
    export(private(args.engine), private(args.raw), args.archives, private(args.baseline), private(args.target))
