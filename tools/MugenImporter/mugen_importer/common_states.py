"""Optional, digest-bound Ikemen state-file resolution for an isolated DEF.

The normal ZIP-only route never guesses an engine or state. This adapter uses
the engine's real data/common1.cns.zss, after authored STs and CMD. It does
not convert the whole library, install a root, or assume an empty native body.
"""
from collections import Counter
from dataclasses import dataclass
from hashlib import sha256
from pathlib import Path, PurePosixPath
import re

from .expressions import parse_expression
from .source_float import bits

ENGINE = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
FILE = 'data/common1.cns.zss'
PIN = {
    FILE: 'd801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0',
    'src/compiler.go': '34d82a65dac5e51077781833ef0c76f3a6790216dfd71a7afcb9237dc2adf6fb',
    'src/char.go': '57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed',
}


@dataclass(frozen=True)
class CommonSource:
    text: str
    threshold: str
    order: tuple
    archive: tuple
    air: str
    info: tuple
    guard_bytecode: str | None = None
    held_animation_source: str | None = None
    horizontal_input_source: str | None = None
    mugen_version_source: str | None = None
    collision_system_source: str | None = None


def require(ok, message):
    if not ok:
        raise ValueError('Ikemen common: ' + message)


def content(source):
    return tuple((k, sha256(v.encode('utf-8')).hexdigest()) for k, v in source.items())


def resolve(directory, source, air, members, dependencies, missing):
    """Require an explicit pinned engine and an unambiguous isolated search domain."""
    info = source.source_info
    require(not info.get('coordinateScopeError') and len(missing) == 1 and
            missing[0]['field'] == 'stcommon' and missing[0]['expression'].strip('"').lower() == 'common1.cns'
            and 'stcommon' not in dependencies and 'commandMember' in info and 'characterCnsMember' in info,
            'expected one missing DEF stcommon = common1.cns and otherwise complete source inputs')
    require(not info.get('ikemenversion') and info.get('localcoord', '320').replace(' ', '') in ('320', '320,240'),
            'only the verified native coordinate scale is supported')
    root = Path(directory).resolve()
    shadows = ('common1.cns', 'common1.cns.zss', 'data/common1.cns')
    require(not any(PurePosixPath(key).name.lower() in shadows[:2] for key in members)
            and not any((root / path).exists() for path in shadows),
            'an earlier search candidate could shadow the common state file')
    files = {}
    for path, digest in PIN.items():
        entry = root / path
        require(entry.resolve().is_relative_to(root) and entry.is_file() and entry.stat().st_size < 4 * 1024**2,
                'missing verified engine input ' + path)
        raw = entry.read_bytes().replace(b'\r\n', b'\n')
        require(sha256(raw).hexdigest() == digest, 'unexpected source digest ' + path)
        files[path] = raw.decode('utf-8-sig')
    threshold, = re.findall(r'(?m)^\s*cm\.stand\.friction_threshold = ([0-9.]+)$', files['src/char.go'])
    ranked = []
    for key in dependencies:
        if not re.fullmatch(r'st[0-9]*', key):
            continue
        suffix = key[2:] or '0'
        require(len(suffix) <= 10 and int(suffix) <= 2147483647, 'state index overflow')
        ranked.append((int(suffix), key))
    require(ranked and len(set(n for n, _ in ranked)) == len(ranked), 'ambiguous state-file ordering')
    order = tuple((role, dependencies[role]) for role in [k for _, k in sorted(ranked)] + ['cmd'])
    require(all(name in source and name.lower().endswith(('.cns', '.cmd')) for _, name in order),
            'unverified authored state-file dialect')
    # Optional extra source receipt. Existing scopes do not require the
    # bytecode proof; only the new guard contract can consume it.
    from .common_guard import BYTECODE
    extra=root/'src/bytecode.go';guard_bytecode=None
    if extra.resolve().is_relative_to(root) and extra.is_file() and extra.stat().st_size<4*1024**2:
        if sha256(extra.read_bytes().replace(b'\r\n',b'\n')).hexdigest()==BYTECODE:guard_bytecode=BYTECODE
    from .common_ground_hit import ANIMATION_SOURCE
    animation=root/'src/anim.go';held_proof=None
    if animation.resolve().is_relative_to(root) and animation.is_file() and animation.stat().st_size<4*1024**2:
        if sha256(animation.read_bytes().replace(b'\r\n',b'\n')).hexdigest()==ANIMATION_SOURCE:held_proof=ANIMATION_SOURCE
    input_source=root/'src/input.go';input_proof=None
    input_sha='8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37'
    if input_source.resolve().is_relative_to(root) and input_source.is_file() and input_source.stat().st_size<4*1024**2:
        if sha256(input_source.read_bytes().replace(b'\r\n',b'\n')).hexdigest()==input_sha:input_proof=input_sha
    version_source=root/'src/common.go';version_proof=None
    version_sha='1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b'
    if version_source.resolve().is_relative_to(root) and version_source.is_file() and version_source.stat().st_size<4*1024**2:
        if sha256(version_source.read_bytes().replace(b'\r\n',b'\n')).hexdigest()==version_sha:version_proof=version_sha
    system_source=root/'src/system.go';collision_proof=None
    system_sha='cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1'
    if system_source.resolve().is_relative_to(root) and system_source.is_file() and system_source.stat().st_size<4*1024**2:
        if sha256(system_source.read_bytes().replace(b'\r\n',b'\n')).hexdigest()==system_sha:collision_proof=system_sha
    return CommonSource(files[FILE], threshold, order, content(source), sha256(air.encode()).hexdigest(),
                        tuple(info.items()),guard_bytecode,held_proof,input_proof,version_proof,collision_proof)


def parse_blocks(lines):
    """Parse the two proved, flat conditional ZSS bodies into ordered typed instructions.

    Preserve the actual expression tree, including cond vs ifElse, the interval,
    persistent(0) at block scope and the sysVar assignment before changeAnim.
    No CNS surrogate or literal target substitution is created.
    """
    def expression(raw):
        def node(e):
            return [e.kind, e.value, *[node(a) for a in e.args]]
        return node(parse_expression(raw))

    blocks = []
    active = None
    for line_number, row in lines:
        code = row.partition('#')[0].strip()
        if not code:
            continue
        if active is None:
            start = re.fullmatch(r'(persistent\(0\) )?if (.+) \{', code)
            require(start, 'unsupported ZSS block')
            active = [line_number, bool(start[1]), expression(start[2]), []]
        elif code == '}':
            require(active[3], 'empty ZSS body')
            blocks.append(active)
            active = None
        elif (assign := re.fullmatch(r'sysVar\(([0-9]+)\) := (.+);', code)):
            active[3].append(['sysvar', ['index', expression(assign[1])], ['value', expression(assign[2])]])
        else:
            controller = re.fullmatch(r'(changeAnim|velSet|changeState)\{(.+)\}', code)
            require(controller, 'unsupported ZSS instruction')
            operation = [controller[1].lower()]
            for field in controller[2].split(';'):
                name, sep, raw = field.strip().partition(':')
                require(sep and name in ('x', 'y', 'ctrl', 'value'), 'unknown ZSS operand')
                operation.append([name, expression(raw.strip())])
            active[3].append(operation)
    require(active is None and blocks, 'partial state program')
    return blocks


def movement(ir, default_threshold):
    owner = ir['sourceInfo']['characterCnsMember']
    tables = [s for s in ir['otherSections'] if s['file'] == owner and
              (s['title'] == 'movement' or s['title'].endswith('.movement'))]
    require(len(tables) == 1 and tables[0]['title'] == 'movement', 'ambiguous movement source')
    row, = tables
    receipt = {}
    for key in ('stand.friction', 'stand.friction.threshold', 'yaccel'):
        values = [v for k, v in row['entries'] if k == key]
        if not values and key == 'stand.friction.threshold':
            values = [default_threshold]
        require(len(values) == 1, 'unresolved movement constant ' + key)
        receipt[key] = bits(values[0], row, key)
        require(0 < float(values[0]) <= (1 if key == 'stand.friction' else 16), 'unproved ' + key)
    return receipt


def program(number, begin, end, lines, ir, source, *, descending=False):
    header = re.fullmatch(r'\[StateDef ([0-9]+); type: ([SA]); physics: ([SA]);(?: sprpriority: (0);)?\]',
                          lines[begin-1].strip())
    require(header and int(header[1]) == number and header[2] == header[3], 'unknown ZSS header')
    blocks = parse_blocks(enumerate(lines[begin:end-1], begin+1))
    clocks = []
    for animation in ((0, 5) if number == 0 else range(41, 47)):
        entries = [r for r in ir['actions'] if r['action'] == animation]
        # In this verified domain, the optional descending AIRs are absent.
        # Never add a missing action or map it to its ascending counterpart.
        if animation in (44, 45, 46):
            if not descending:
                require(not entries, 'unverified descending animation')
                continue
            if not entries:continue
            from .state200 import collision_boxes
            require(len(entries)==1 and not any(collision_boxes(entries[0],1,normalize_edges=True)), 'unproved nonattacking descending AIR')
        require(len(entries) == 1 and entries[0]['loop_start'] is None, 'missing or nondefault AIR clock')
        durations = [frame['time'] for frame in entries[0]['frames']]
        require(0 < len(durations) <= 1024 and all(0 < v <= 3600 for v in durations[:-1]) and
                (durations[-1] == -1 if number == 50 else 0 < durations[-1] <= 3600), 'unproved AIR duration')
        clocks.append(dict(action=animation, durations=durations))
    if number==50 and descending:require(any(a['action']>=44 for a in clocks),'missing owned descending AIR')
    return dict(format=1, sourceSha256=PIN[FILE], line=begin, state=number, stateType=header[2],
                physics=header[3], spritePriority=int(header[4]) if header[4] is not None else None,
                movement=movement(ir, source.threshold), animations=clocks, blocks=blocks)


def compile_library(sources, raw_air, ir, *, standing_only=False, public_jump=False, public_crouch=False, public_walk=False, public_run=False, descending=False, public_backdash=False, public_guard=False):
    source = getattr(sources, 'native_common', None)
    if source is None:
        require(getattr(sources, '_archive_common', None) is None, 'lost archive state source')
        return None
    require(source is getattr(sources, '_archive_common', None) and isinstance(source, CommonSource) and
            source.archive == content(sources) and source.air == sha256(raw_air.encode()).hexdigest() and
            source.info == tuple(sources.source_info.items()), 'source changed after archive resolution')
    members = {member for _, member in source.order}
    require(all(s['file'] in members for s in ir['states']), 'state outside native compiler inputs')
    declared = Counter()
    selected = {}
    order = []
    repeated = 0
    for role, member in source.order:
        # Preserve repeated ST occurrences. Only the first positive definition
        # wins. A second read is not a second actor or a second root program.
        entries = [(s['number'], s['line']) for s in ir['states'] if s['file'] == member and s['number'] >= 0]
        raw = [(int(m[1]), i) for i, row in enumerate(sources[member].split('\n'), 1)
               if (m := re.fullmatch(r'\s*\[statedef\s+([0-9]{1,9})\s*\]\s*',
                                     row.partition(';')[0], re.I))]
        require(entries == raw, 'unproved CNS state inventory')
        order.append(dict(role=role, member=member, repeated=declared[member] > 0))
        if declared[member]:
            repeated += len(entries)
        for n, line in entries:
            selected.setdefault(n, dict(role=role, file=member, line=line))
        declared[member] += 1
    lines = source.text.splitlines()
    headers = [(int(m[1]), i) for i, row in enumerate(lines, 1)
               if (m := re.match(r'^\[StateDef\s+([0-9]+);', row, re.I))]
    require(len(headers) == len(set(n for n, _ in headers)) == 53, 'incomplete common state inventory')
    effective, shadowed, products = [], [], []
    for i, (number, line) in enumerate(headers):
        if number in selected:
            shadowed.append(dict(state=number, line=line, winner=selected[number]))
            continue
        effective.append(number)
        if number == 0 or number == 50 and not standing_only:
            end = headers[i+1][1] if i+1 < len(headers) else len(lines)+1
            body = program(number, line, end, lines, ir, source, descending=descending)
            products.append(dict(program=body, dependencyClosed=False, finalLinked=False))
    library=dict(engine=ENGINE, file=FILE, sha256=PIN[FILE], order=order, selected=sorted(effective),
                 declarations={str(n): line for n, line in headers}, shadowed=shadowed,
                 repeatedPositiveDefinitions=repeated, products=products)
    if public_jump:
        from .common_jump_start import program as jump_program
        body=jump_program(source,library,ir,require,PIN[FILE])
        products.append(dict(program=body,dependencyClosed=False,finalLinked=False))
        products.sort(key=lambda p:p['program']['state'])
    if public_crouch:
        from .common_crouch import program as crouch_program
        library['crouchProgram']=dict(program=crouch_program(source,library,ir,require,PIN[FILE]),
                                      dependencyClosed=False,finalLinked=False)
    if public_walk:
        from .common_walk import program as walk_program
        products.append(dict(program=walk_program(source,library,ir,require,PIN[FILE]),dependencyClosed=False,finalLinked=False))
        products.sort(key=lambda p:p['program']['state'])
    if public_run:
        from .common_run import program as run_program
        products.append(dict(program=run_program(source,library,ir,require,PIN[FILE]),dependencyClosed=False,finalLinked=False))
        products.sort(key=lambda p:p['program']['state'])
    if public_backdash:
        from .common_backdash import program as bb_program
        library['backdashProgram']=dict(program=bb_program(source,library,ir,require,PIN[FILE]),dependencyClosed=False,finalLinked=False)
    if public_guard:
        from .common_guard import program as guard_program
        library['guardProgram']=dict(program=guard_program(source,library,ir,sources,None,require,PIN[FILE]),dependencyClosed=False,finalLinked=False)
    return library


def bind(library, dependency, kind):
    """Return None for an ordinary source edge. Never resolve an opponent StateDef or helper."""
    n = dependency['target']
    if not library or kind != 'changestate' or n not in library['selected']:
        return None
    generated = any(p['program']['state'] == n for p in library['products']) or ('crouchProgram' in library and n in (10,11,12)) or ('backdashProgram' in library and n in (105,106)) or ('guardProgram' in library and n in (120,130,131,140))
    dependency.update(adapter=None, provider='ikemen-common-zss',
                      definitionLine=library['declarations'][str(n)], sourceSha256=library['sha256'],
                      generated=generated, dependencyClosed=False, finalLinked=False)
    return generated


def record(library, report):
    if not library:
        return
    report['nativeCommon'] = library
    report['coverage'].setdefault('parsedAllSourceStates', report['coverage']['parsed'])
    for entry in library['products']:
        p = entry['program']
        n = p['state']
        require(n not in report['coverage']['parsed'], 'local root shadowed by common')
        edges = []
        if n==40 and 'instructions' in p:
            dependency=dict(target=50,adapter=None,file=FILE,line=115)
            bind(library,dependency,'changestate')
            edges.append(dependency)
        for line, _, _, commands in p.get('blocks',[]):
            for kind, *fields in commands:
                if kind == 'changestate':
                    target = dict(fields)['value']
                    require(target[0] == 'number', 'unsupported state transfer')
                    dependency = dict(target=int(target[1]), adapter=None, file=FILE, line=line)
                    bind(library, dependency, kind)
                    edges.append(dependency)
        report['states'].append(dict(state=n, file=FILE, line=p['line'], capability='ikemen-common-zss',
                                     dependencies=edges, generated=True, closed=False, localSemantics=True))
        for key in ('parsed', 'generated', 'parsedAllSourceStates'):
            report['coverage'][key] = sorted(set(report['coverage'][key]) | {n})
        report['unroutedStates'] = sorted(set(report['unroutedStates']) | {n})
    if 'crouchProgram' in library:
        for row in library['crouchProgram']['program']['states']:
            n=row['state'];deps=[]
            if n in (10,12):
                dep=dict(target=11 if n==10 else 0,adapter=None,file=FILE,line=49 if n==10 else 68)
                bind(library,dep,'changestate');deps.append(dep)
            report['states'].append(dict(state=n,file=FILE,line=row['line'],capability='ikemen-common-zss-crouch',
                                         dependencies=deps,generated=True,closed=False,localSemantics=True))
            for key in ('parsed','generated','parsedAllSourceStates'):
                report['coverage'][key]=sorted(set(report['coverage'][key]) | {n})
            report['unroutedStates']=sorted(set(report['unroutedStates']) | {n})


    if 'backdashProgram' in library:
        for row in library['backdashProgram']['program']['states']:
            n=row['state'];dep=dict(target=106 if n==105 else 0,adapter=None,file=FILE,line=198 if n==105 else 214)
            bind(library,dep,'changestate')
            report['states'].append(dict(state=n,file=FILE,line=row['line'],capability='ikemen-common-zss-backdash',
                                         dependencies=[dep],generated=True,closed=False,localSemantics=True))
            for key in ('parsed','generated','parsedAllSourceStates'):report['coverage'][key]=sorted(set(report['coverage'][key])|{n})
            report['unroutedStates']=sorted(set(report['unroutedStates'])|{n})


    if 'guardProgram' in library:
        for row in library['guardProgram']['program']['states']:
            n=row['state']
            report['states'].append(dict(state=n,file=FILE,line=row['line'],capability='ikemen-common-zss-ground-guard',
                                         dependencies=[],generated=True,closed=False,localSemantics=True))
            for key in ('parsed','generated','parsedAllSourceStates'):report['coverage'][key]=sorted(set(report['coverage'][key])|{n})
            report['unroutedStates']=sorted(set(report['unroutedStates'])|{n})


def compile_jump_start(sources, raw_air):
    """Generate the actual selected public State 40 as an isolated product.

    The ordinary full-character compiler is deliberately unchanged until
    the nested program has a proved host and snapshot contract.
    """
    from .common_jump_start import program as jump_program
    from .source_ir import build_ir
    ir=build_ir(sources,raw_air)
    library=compile_library(sources,raw_air,ir,standing_only=True)
    require(library is not None,'jump source requires an explicit verified external library')
    source=sources.native_common
    p=jump_program(source,library,ir,require,PIN[FILE])
    return dict(program=p,dependency=dict(target=50,kind='changestate',line=115,file=FILE,
                provider='ikemen-common-zss' if 50 in library['selected'] else 'archive',
                dependencyClosed=False,finalLinked=False),dependencyClosed=False,finalLinked=False)


def compile_crouch(sources, raw_air):
    """Generate selected public 10/11/12, without claiming a live host."""
    from .common_crouch import program as crouch_program
    from .source_ir import build_ir
    ir=build_ir(sources,raw_air)
    library=compile_library(sources,raw_air,ir,standing_only=True)
    require(library is not None,'crouch source requires an explicit verified external library')
    p=crouch_program(sources.native_common,library,ir,require,PIN[FILE])
    dependencies=[]
    for source,target,line in ((10,11,49),(12,0,68)):
        dependencies.append(dict(source=source,target=target,kind='changestate',line=line,file=FILE,
            provider='ikemen-common-zss' if target in library['selected'] else 'archive',
            dependencyClosed=False,finalLinked=False))
    return dict(program=p,dependencies=dependencies,dependencyClosed=False,finalLinked=False)


def compile_walk(sources, raw_air):
    """Generate selected public State 20; host entry/exit remain unlinked."""
    from .common_walk import program as walk_program
    from .source_ir import build_ir
    ir=build_ir(sources,raw_air)
    library=compile_library(sources,raw_air,ir,standing_only=True)
    require(library is not None,'walk source requires an explicit verified external library')
    p=walk_program(sources.native_common,library,ir,require,PIN[FILE])
    standing=[row['program'] for row in library['products'] if row['program']['state']==0]
    require(len(standing)==1,'walk stop audit requires the selected public standing program')
    return dict(program=p,standingProgram=standing[0],dependencies=[],dependencyClosed=False,finalLinked=False)


def compile_run(sources, raw_air):
    """Generate selected public 100 and its actual public 0 destination."""
    from .common_run import program as run_program
    from .source_ir import build_ir
    ir=build_ir(sources,raw_air)
    library=compile_library(sources,raw_air,ir,standing_only=True)
    require(library is not None,'run source requires an explicit verified external library')
    p=run_program(sources.native_common,library,ir,require,PIN[FILE])
    standing=[row['program'] for row in library['products'] if row['program']['state']==0]
    require(len(standing)==1,'run release requires selected public standing program')
    return dict(program=p,standingProgram=standing[0],dependency=dict(source=100,target=0,kind='changestate',
                line=185,file=FILE,provider='ikemen-common-zss',dependencyClosed=False,finalLinked=False),
                dependencyClosed=False,finalLinked=False)


def compile_backdash(sources,raw_air):
    """Compile selected 105/106 and actual 0, without a live BB host."""
    from .common_backdash import program as backdash_program
    from .source_ir import build_ir
    ir=build_ir(sources,raw_air)
    library=compile_library(sources,raw_air,ir,standing_only=True)
    require(library is not None,'backdash requires verified external library')
    p=backdash_program(sources.native_common,library,ir,require,PIN[FILE])
    standing=[r['program'] for r in library['products'] if r['program']['state']==0]
    require(len(standing)==1,'backdash release requires selected public standing program')
    deps=[dict(source=a,target=b,kind='changestate',line=line,file=FILE,provider='ikemen-common-zss',
               dependencyClosed=False,finalLinked=False) for a,b,line in ((105,106,198),(106,0,214))]
    return dict(program=p,standingProgram=standing[0],dependencies=deps,dependencyClosed=False,finalLinked=False)


def compile_guard(sources, raw_air, ikemen_root):
    """Generate actual ground guard body and functions; no live host."""
    from .common_guard import program as guard_program
    from .source_ir import build_ir
    ir=build_ir(sources,raw_air)
    library=compile_library(sources,raw_air,ir,standing_only=True)
    require(library is not None,'guard requires verified external library')
    p=guard_program(sources.native_common,library,ir,sources,ikemen_root,require,PIN[FILE])
    return dict(program=p,dependencyClosed=False,finalLinked=False)


def compile_guard_hit(sources, raw_air, ikemen_root):
    """Selected 150/151/152/153; external hit timing and live host unlinked."""
    from .common_guard_hit import program as hit_program
    from .source_ir import build_ir
    ir=build_ir(sources,raw_air)
    library=compile_library(sources,raw_air,ir,standing_only=True)
    require(library is not None,'guard hit requires verified external library')
    p=hit_program(sources.native_common,library,ir,sources,ikemen_root,require,PIN[FILE])
    return dict(program=p,dependencyClosed=False,finalLinked=False)


def compile_ground_hit(sources, raw_air, ikemen_root):
    """Selected public 5000/5001/5010/5011; no live contact or host link."""
    from .common_ground_hit import program as hit_program
    from .source_ir import build_ir
    ir=build_ir(sources,raw_air)
    library=compile_library(sources,raw_air,ir,standing_only=True)
    require(library is not None,'normal hit requires verified external library')
    p=hit_program(sources.native_common,library,ir,sources,ikemen_root,require,PIN[FILE])
    return dict(program=p,dependencyClosed=False,finalLinked=False)
