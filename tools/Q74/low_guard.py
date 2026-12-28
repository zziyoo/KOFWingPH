"""Extend the verified owned, standing guard with the same owner's low guard."""
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Q69'))
from owned_battle import PACKS, archive_inputs, build_ir, encode, require
from owned_guard import _site, collision_boxes, compile_guard as compile_standing
from owned_root import command_domain


def _commands(ir):
    # The host permits one horizontal back edge and then either held back
    # or held down-back. Exact D and B do not match DB. Exclude all other
    # potential vertical sequences before reusing the horizontal proof.
    commands = []
    for spec, row in zip(command_domain(ir), ir['commands'], strict=True):
        fields = dict(row['entries'])
        parts = [p.strip() for p in fields['command'].split(',')]
        if spec['role'] == 'vertical':
            if any('U' in token for token in parts):
                continue
            if len(parts) >= 18 and set(parts) == {'D'} and spec['time'] == '0':
                continue
            require(parts in (['/$D'], ['D']), 'unlinked descending command')
        elif spec['role'] not in ('back', 'holdback'):
            continue
        token = {'back': 'B', 'holdback': '/$B', 'down': 'D', 'holddown': '/$D'}.get(spec['name'])
        require(parts == [token] and spec['time'] == '1' and fields.get('buffer.time', '1') == '1',
                'unproved human guard command')
        commands.append(dict(name=spec['name'], line=spec['line'], command=token, time=1, buffer=1))
    require(len(commands) == 4 and len({c['name'] for c in commands}) == 4, 'ambiguous guard commands')
    return commands


def _air(ir, number):
    rows = [a for a in ir['actions'] if a['action'] == number]
    require(len(rows) == 1 and rows[0]['loop_start'] is None, 'ambiguous low guard animation')
    a, = rows
    times = [f['time'] for f in a['frames']]
    require(times and (times == [-1] if number in (131, 151) else all(0 < t <= 600 for t in times))
            and not any(f['x'] or f['y'] or f['flip'] for f in a['frames']), 'unproved low guard timing')
    attack, hurt = (collision_boxes(a, i, normalize_edges=True) for i in (1, 2))
    require(not any(attack) and all(hurt), 'unproved low guard boxes')
    return dict(action=number, durations=times, boxes=hurt)


def compile_guard(archives: Path, engine: Path) -> dict:
    """Input and receiver only. The attacking owner supplies its own AIR and HitDef."""
    paths = [p for p in Path(archives).glob('*.zip')
             if sha256(p.read_bytes()).hexdigest() == PACKS['CloneZero2000']]
    require(len(paths) == 1, 'missing or duplicate owned guard source')
    src, air, missing, prov = archive_inputs(paths[0])
    require(not missing, 'missing owned guard dependency')
    ir = build_ir(src, air)
    standing = compile_standing(ir, prov, engine)
    base = sha256(encode(standing)).hexdigest()
    require(base == '42a07325530faa9d029947b1f38644427e4b67a5e53d785a4453cb86ce9f5338',
            'unknown standing guard library')
    owner = prov['dependencies']['stcommon']
    states = []
    for number, expected in (
            (131, dict(type='C', physics='C', ctrl='0')),
            (152, dict(type='C', physics='N', movetype='H', velset='0,0')),
            (153, dict(type='C', physics='C', movetype='H', anim='151'))):
        matches = [s for s in ir['states'] if s['number'] == number]
        require(len(matches) == 1 and matches[0]['file'] == owner, 'ambiguous low guard state')
        s, = matches
        lines = [c['line'] for c in s['controllers']]
        require(dict(s['entries']) == expected and len(s['entries']) == len(expected) and
                lines and lines[0] > s['line'] and lines == sorted(set(lines)) and
                all(c['file'] == owner for c in s['controllers']), 'unproved low guard schedule')
        states.append(dict(state=number, line=s['line'], header=dict(s['entries']),
                           controllers=[_site(c) for c in s['controllers']]))
    return dict(scope='owned-human-low-guard-v1', baseSha256=base,
                archiveSha256=standing['archiveSha256'], definitionSha256=standing['definitionSha256'],
                ownerSha256=standing['ownerSha256'], airSha256=standing['airSha256'],
                commandSha256=ir['sourceFiles'][ir['sourceInfo']['commandMember']], commands=_commands(ir),
                states=states, animations=[_air(ir, n) for n in (121, 131, 141, 151)],
                dependencyClosed=False, finalLinked=False)
