"""Private proof of a single unguarded, ground-level cross-owner contact."""
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Q64'))
from owned_motion import PACKS, PINS, archive_inputs, build_ir, require
from owned_normal import _air, compile_normal
from mugen_importer.common_states import compile_library

TARGET = 'f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'


def _role(ir, prov, state, air, boxes):
    info = ir['sourceInfo']
    cns = prov['dependencies']['cns']
    require(not info.get('coordinateScopeError') and not info.get('ikemenversion') and
            info.get('localcoord', '320').replace(' ', '') in ('320', '320,240') and
            info['characterCnsMember'] == cns and info['definitionMember'] == prov['definition'],
            'unproved mixed contact coordinates')

    def constants(section):
        rows = [s for s in ir['otherSections'] if s['file'] == cns and s['title'] == section]
        require(len(rows) == 1 and len(dict(rows[0]['entries'])) == len(rows[0]['entries']),
                'ambiguous mixed contact constants')
        return dict(rows[0]['entries'])

    size, data = constants('size'), constants('data')
    require(size['xscale'] == size['yscale'] == '1' and size['draw.offset'].replace(' ', '') == '0,0',
            'unproved mixed contact transform')
    # attackBase/defenceBase come from the selected [Data] section. The
    # host admits only live singles without fall, super or custom scaling.
    values = dict(life=data['life'], attack=data['attack'], defence=data['defence'], front=size['ground.front'])
    require(all(v.isdigit() and 0 < int(v) <= 100000 for v in values.values()), 'invalid contact constants')
    require(not any(c['type'] in (('attackmulset',) if boxes == 'attack' else
                    ('defencemulset', 'defensemulset', 'nothitby', 'hitby', 'hitoverride'))
                    for s in ir['states'] if s['number'] in (-3, -2, -1, state['number'])
                    for c in s['controllers']), 'unproved mixed damage or immunity controller')
    return dict(archiveSha256=prov['zipSha256'], definitionSha256=prov['definitionSha256'],
                cnsSha256=prov['memberSha256'][cns], stateSha256=prov['memberSha256'][state['file']],
                airSha256=prov['memberSha256'][prov['dependencies']['anim']],
                localcoord=[320, 240], constants={k: int(v) for k, v in values.items()},
                state=state['number'], line=state['line'], action=air['action'],
                durations=air['durations'], boxes=air[boxes])


def compile_contact(archives: Path, engine: Path) -> dict:
    """Resolve both exact DEF graphs and keep the two independent AIR clocks."""
    archives, engine = Path(archives), Path(engine).resolve()
    selected = {}
    for path in archives.glob('*.zip'):
        digest = sha256(path.read_bytes()).hexdigest()
        if digest in (PACKS['CloneZero2000'], TARGET):
            require(digest not in selected, 'ambiguous mixed contact archive')
            selected[digest] = path
    require(len(selected) == 2, 'missing mixed contact archive')
    for name, digest in PINS.items():
        path = engine / name
        require(path.resolve().is_relative_to(engine) and path.is_file() and
                sha256(path.read_bytes()).hexdigest() == digest, 'unproved contact engine ' + name)

    a, aa, missing, ap = archive_inputs(selected[PACKS['CloneZero2000']])
    require(not missing and ap['zipSha256'] == PACKS['CloneZero2000'], 'unproved attacker dependencies')
    ai = build_ir(a, aa)
    normal = compile_normal(ai)
    body, = [s for s in ai['states'] if s['number'] == normal['state']]
    action, = [r for r in normal['animations'] if r['action'] == body['number']]
    hit, = [c for c in normal['controllers'] if c['kind'] == 'hitdef']
    attacker = _role(ai, ap, body, action, 'attack')
    attacker['hitDefSite'] = hit['line']

    # The receiver repeats a state member and references an external common.
    # Retain compiler order and prove its own standing declaration wins.
    t, ta, missing, tp = archive_inputs(selected[TARGET], ikemen_root=engine)
    require(not missing and tp['zipSha256'] == TARGET and t.native_common.collision_system_source,
            'unproved receiver dependencies or collision engine')
    ti = build_ir(t, ta)
    library = compile_library(t, ta, ti, standing_only=True)
    winner, = [r['winner'] for r in library['shadowed'] if r['state'] == 0]
    idle, = [s for s in ti['states'] if s['number'] == 0 and s['file'] == winner['file']
             and s['line'] == winner['line']]
    require(dict(idle['entries']) == dict(type='S', physics='S', sprpriority='0') and
            len(idle['entries']) == 3, 'unproved standing receiver')
    target = _role(ti, tp, idle, _air(ti, 0), 'hurt')
    target['selectedRole'] = winner['role']
    return dict(scope='owned-normal-to-authored-idle-v1', attacker=attacker, target=target,
                engine={**PINS, 'src/system.go': t.native_common.collision_system_source},
                dependencyClosed=False, finalLinked=False)
