"""Reproduce the Stage 32 dependency audit; this is not an acceptance validator."""
import argparse
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/MugenImporter'))
from mugen_importer import state_rising_tackle as weak, state_reentry, state200
from mugen_importer.state205215 import move_scope
from mugen_importer.air import parse_air

PARENT = {
    'default.binding.json': '02b6ddd4d79c0400aed4c45140605ff3b03e0a5d2fe4eccebf008beb3b2e778e',
    'default.fighter.json': '52a4b108a32ded9497d8f6384fc3fa6e03b382b178f8f00954a6c12729f61586',
    'default.source.json': '7c5423bae2bb56d2545867a975710c14133d038ad8d61cef490ad6f0dc1d4e01',
    'mode2.binding.json': '8b2bc58fc190dd50132f94ff48696635b7b956b33271ed9533fe8d823f8f7d84',
    'mode2.fighter.json': '68719c71c4348dd13eacc679e2b5dce7e4922f63c3f8557ba3becdc4c60db7ff',
    'mode2.source.json': 'b8930405c49025db4a68a2cd752ae66cedd2de7e0a8c47c1892374c6b0b69b5b',
}
ENGINE = 'cc101cd82e6cb3c31b37b15ae7ba1104e5758fe835d6ce6c31da4bb4c62a7c9b'
# Same pinned source with two extra probe fields (`helperRisingTackleStrong`,
# `rootRisingTackleStrong`) used only for the Stage 32 Helper clock evidence.
HELPER_ENGINE = 'f461cff3463e31eebef0a42146822b7919be4288611ead838594beef564bf6f7'
CONFIG = '7732670d10806157c548420949df3e65b906e2cbe6e1a0f456e467b0d7be256c'


def require(value, message):
    if not value:
        raise ValueError(message)


def record(section):
    result = defaultdict(list)
    for key, value in section.entries:
        result[key].append(value)
    return {'line': section.line, **result, 'type': section.one('type', '')}


def inspect_source(root):
    archive, manifest = root / 'local-mugen/terry.zip', root / 'data/imported-characters/terry98/manifest.json'
    prior = weak.inspect_source(archive, manifest)
    with zipfile.ZipFile(archive) as z:
        raw = {name: z.read(next(n for n in z.namelist() if n.endswith('/' + name)))
               for name in ('Terry-S.cns', 'Terry.cmd', 'Helper.cns', 'Terry-2-3.cns', 'Terry.air')}
    sections = {name: state_reentry.script_sections(data) for name, data in raw.items() if name != 'Terry.air'}
    state, controllers = move_scope(sections['Terry-S.cns'], 1210)
    landing, landing_controllers = move_scope(sections['Terry-S.cns'], 1215)
    cmd = sections['Terry.cmd']
    command, = (s for s in cmd if s.title == 'command' and state200.normalized(s.one('command')) == '~f,d,df,y')
    entries = [s for s in cmd if s.one('type', '').lower() == 'changestate' and s.one('value', '') == '1210']
    actions, _ = parse_air(raw['Terry.air'].decode('latin1'))
    action_rows = {}
    for action in actions:
        if action['action'] in (1210, 1211, 1215):
            indices = state200.validate_manifest(manifest, state200.manifest_hashes(prior['zipSha256'], prior['members']), action)
            action_rows[str(action['action'])] = {
                'duration': sum(frame['time'] for frame in action['frames']),
                'frames': action['frames'], 'spriteIndices': indices,
                'clsn1': state200.collision_boxes(action, 1, normalize_edges=True),
                'clsn2': state200.collision_boxes(action, 2, normalize_edges=True),
            }
    hashes = {name: sha256((root / 'data/imported-characters/terry98-stage31-recovery-r2' / name).read_bytes()).hexdigest()
              for name in PARENT}
    require(hashes == PARENT, 'rescued Stage 31 parent identity mismatch')
    _, permissions = move_scope(sections['Terry-2-3.cns'], -2)
    _, helper = move_scope(sections['Helper.cns'], 99999)
    return {
        'status': 'dependency-audit-only', 'stateChain': [1210, 1215],
        'state1201Exists': any(s.title == 'statedef 1201' for s in sections['Terry-S.cns']),
        'zipSha256': prior['zipSha256'], 'manifestSha256': prior['manifestSha256'],
        'parentSha256': hashes, 'sourceSha256': {n: sha256(b).hexdigest() for n, b in raw.items()},
        'command': {'line': command.line, **{k: command.one(k) for k in ('command', 'time')}},
        'entries': [record(s) for s in entries], 'state': record(state),
        'controllers': [record(s) for s in controllers],
        'landing': record(landing), 'landingControllers': [record(s) for s in landing_controllers],
        'actions': action_rows,
        'helper': [record(s) for s in helper if s.values('var(15)') or s.values('var(17)')],
        'permissions': [record(s) for s in permissions if s.values('var(1)') or s.values('var(2)')],
        'ordinaryWindows': prior['normalWindows'],
    }


def read_helper_trace(path):
    """Read a Helper-clock probe produced by the extended (same-source) native engine."""
    metadata = json.loads(path.with_name(path.stem + '-metadata.json').read_bytes())
    data = path.read_bytes()
    require(sha256(data).hexdigest() == metadata['trace_sha256'], f'{path}: trace digest mismatch')
    stderr = path.with_name(path.stem + '-stderr.txt')
    require(stderr.is_file() and 'COMBAT_RESEARCH_DONE ' + path.stem in stderr.read_text(),
            f'{path}: missing completion')
    require(metadata['executable_sha256'] == HELPER_ENGINE, f'{path}: unpinned helper-probe engine')
    require(metadata['config_sha256'] == CONFIG, f'{path}: unpinned config')
    require(metadata['rng_seed'] == 1337, f'{path}: seed mismatch')
    rows = [json.loads(line) for line in data.splitlines()]
    require([r['frame'] for r in rows if r['phase'] == 'end'] == list(range(156)),
            f'{path}: incomplete 155-frame probe')
    return rows


def helper_clock(rows, start, end):
    """Per-frame (state, helper var14, helper var15, root command, hitPause) for P1."""
    result = {}
    for row in rows:
        if row['phase'] == 'after-command' and start <= row['frame'] <= end:
            char = row['chars'][0]
            result[row['frame']] = (char['state'], char.get('helperRisingTackle'),
                                    char.get('helperRisingTackleStrong'),
                                    char.get('rootRisingTackleStrong'), char['hitPause'])
    return result


def read_trace(path):
    metadata = json.loads(path.with_name(path.stem + '-metadata.json').read_bytes())
    data = path.read_bytes()
    require(sha256(data).hexdigest() == metadata['trace_sha256'], f'{path}: trace digest mismatch')
    stderr = path.with_name(path.stem + '-stderr.txt')
    require(stderr.is_file() and 'COMBAT_RESEARCH_DONE ' + path.stem in stderr.read_text(), f'{path}: missing completion')
    require(metadata['executable_sha256'] == ENGINE, f'{path}: unpinned engine')
    require(metadata['config_sha256'] == CONFIG, f'{path}: unpinned config')
    require(metadata['rng_seed'] == 1337, f'{path}: seed mismatch')
    rows = [json.loads(line) for line in data.splitlines()]
    ends = [r for r in rows if r['phase'] == 'end']
    require([r['frame'] for r in ends] == list(range(156)), f'{path}: incomplete 155-frame probe')
    before = [r for r in rows if r['phase'] == 'before-command']
    bits = {'U': 1, 'D': 2, 'B': 4, 'F': 8, 'a': 32, 'b': 64, 'x': 128, 'y': 256}
    schedule = metadata['physical_inputs']
    fixtures = {}
    for file in Path(__file__).parent.glob('*Cases.json'):
        fixtures.update(json.loads(file.read_bytes()))
    require(fixtures.get(path.stem) == schedule, f'{path}: physical fixture mismatch')
    for row in before:
        for seat, char in enumerate(row['chars']):
            want = 0
            for first, last, buttons in schedule[f'p{seat + 1}']:
                if first <= row['frame'] <= last:
                    for button in buttons.split('+'):
                        physical = {'F': 'B', 'B': 'F'}.get(button, button) if seat == 1 else button
                        want |= bits[physical]
            require(char['raw'] == want, f'{path}: physical input mismatch at {row["frame"]}/{seat}')
    transitions = [{k: r[k] for k in ('frame', 'seat', 'from', 'to', 'stateTime')} for r in rows if r['phase'] == 'state-change']
    changes = []
    previous = [1000, 1000]
    for row in ends:
        for seat, char in enumerate(row['chars']):
            if char['life'] < previous[seat]:
                attacker = row['chars'][seat ^ 1]
                changes.append({'frame': row['frame'], 'target': seat + 1, 'amount': previous[seat] - char['life'],
                                'sourceTime': attacker['time'], 'sourceElement': attacker['elem'],
                                'rawHitDef': attacker['hitDef']['damage'], 'sourceVars': attacker['vars']})
            previous[seat] = char['life']
    return {'traceSha256': metadata['trace_sha256'], 'physicalInputs': schedule,
            'transitions': transitions, 'hpChanges': changes,
            'retainedHitDef': [{'frame': r['frame'], 'time': c['time'], 'element': c['elem'],
                               'rawHitDef': c['hitDef']['damage'], 'variance': c['vars']['var21'],
                               'divisor': c['vars']['var23'], 'moveContact': c['moveContact'],
                               'clsn1': c['frame']['clsn1']}
                              for r in rows if r['phase'] == 'after-collision'
                              for c in r['chars'][:1] if c['state'] == 1210 and 25 <= c['time'] <= 30]}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--reference', type=Path, action='append', default=[])
    parser.add_argument('--output', type=Path, required=True)
    options = parser.parse_args()
    require(not options.output.exists(), 'choose a fresh audit output file')
    audit = inspect_source(ROOT)
    audit['probes'] = {}
    for directory in options.reference:
        run = json.loads((directory / 'run-metadata.json').read_bytes())
        require(run['executable_sha256'] == ENGINE and run['terry_archive_sha256'] == audit['zipSha256'], 'run identity mismatch')
        require(run['commit'] == state200.REFERENCE_COMMIT and run['config_sha256'] == CONFIG, 'run commit/config mismatch')
        require(all(run['source_sha256'][n] == h for n, h in audit['sourceSha256'].items()), 'run source mismatch')
        for name in run['executed_cases']:
            require(name not in audit['probes'], f'duplicate probe {name}')
            audit['probes'][name] = read_trace(directory / (name + '.jsonl'))
    options.output.write_text(json.dumps(audit, indent=2, ensure_ascii=True) + '\n', encoding='utf-8')
    print(f'STAGE32_DEPENDENCY_AUDIT: {len(audit["probes"])} signed probes; NOT ACCEPTANCE PASS')


if __name__ == '__main__':
    main()
