"""Private compilation of a two-human, first-round intro. No asset bytes in output."""
from hashlib import sha256
from pathlib import Path, PurePosixPath
import re
import struct
import sys
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/Q66'))
from owned_root import PACKS, archive_inputs, build_ir, encode, read_sections, require
from owned_motion import PINS
from mugen_importer.actual_neutral import compile_neutral
from mugen_importer.combat import decode
from mugen_importer.common_states import FILE

PEER = 'f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'


def identity(path, prov, sounds, *, absent=frozenset()):
    with ZipFile(path) as z:
        sections = read_sections(decode(z.read(prov['definition'])))
        info, = [dict(s.entries) for s in sections if s.title == 'info']
        files, = [dict(s.entries) for s in sections if s.title == 'files']
        def dependency(key):
            target = PurePosixPath(prov['definition']).parent / files[key].strip('"').replace(chr(92), '/')
            require(not target.is_absolute() and '..' not in target.parts, 'untrusted resource')
            item, = [i for i in z.infolist() if i.filename.lower() == str(target).lower()]
            return z.read(item)
        snd = dependency('sound')
        require(snd[:12] == b'ElecbyteSnd\0', 'invalid sound bank')
        count, cursor = struct.unpack_from('<II', snd, 16)
        require(0 < count <= 10000, 'unproved sound bank size')
        found = set()
        for _ in range(count):
            offset, length, group, sample = struct.unpack_from('<IIii', snd, cursor)
            require(0 < length <= len(snd)-cursor-16 and (group, sample) not in found
                    and snd[cursor+16:cursor+20] == b'RIFF', 'invalid opening sample')
            found.add((group, sample))
            cursor = offset
        require(sounds <= found and not absent.intersection(found), 'unlinked opening sound')
        return dict(name=info['name'].strip('"'), author=info['author'].strip('"'),
                    displayName=info['displayname'].strip('"'), archiveSha256=prov['zipSha256'],
                    definitionSha256=prov['definitionSha256'], soundSha256=sha256(snd).hexdigest(),
                    spriteSha256=sha256(dependency('sprite')).hexdigest(), sounds=sorted(sounds),
                    airSha256=prov['memberSha256'][prov['dependencies']['anim']])


def guard(text):
    value = text.strip()
    if value == '1':
        return dict(test='always')
    if m := re.fullmatch(r'(Time|AnimTime|AnimElem)\s*=\s*(\d+)', value, re.I):
        return dict(test=m[1].lower(), value=int(m[2]))
    # Only a single enemy is present. Preserve the two independent operands.
    m = re.fullmatch(r'p2Name\s*=\s*"([^"]+)"\s*\|\|\s*p4Name\s*=\s*"([^"]+)"', value, re.I)
    require(m and value.isascii(), 'unsupported intro predicate')
    return dict(test='names', p2=m[1], p4=m[2])


def site(c, sounds):
    fields, guards, groups = {}, [], {}
    for k, v in c['entries']:
        if k == 'triggerall':
            require(not groups, 'late intro predicate')
            guards.append(guard(v))
        elif re.fullmatch(r'trigger[1-9]\d*', k):
            groups.setdefault(int(k[7:]), []).append(guard(v))
        else:
            require(k not in fields, 'duplicate intro field')
            fields[k] = v
    kind = c['type']
    require(groups and list(groups) == list(range(1, len(groups)+1)) and
            fields.pop('type').lower() == kind, 'unsupported intro order')
    if kind == 'changestate':
        require(set(fields) == {'value'} and fields['value'].isdigit(), 'unsupported intro transfer')
        effect = dict(target=int(fields['value']))
    elif kind == 'assertspecial':
        require(fields in (dict(flag='Intro'), dict(flag='Intro',flag2='NoBarDisplay')), 'unsupported intro flags')
        effect = dict(intro=True, hideBar='flag2' in fields)
    else:
        require(kind == 'playsnd' and set(fields) <= {'value','volume'}, 'unsupported intro controller')
        m = re.fullmatch(r'S(\d+),(\d+)', fields['value'])
        require(m, 'unsupported intro sound')
        effect = dict(group=int(m[1]), sample=int(m[2]), channel=-1)
        sounds.add((int(m[1]), int(m[2])))
        if 'volume' in fields:
            effect['volume'] = int(fields['volume'])
    return dict(line=c['line'], kind=kind, all=guards, groups=list(groups.values()), effect=effect)


def select(ir, prov, number):
    # ST members precede the fallback stcommon. Reject ties within ST.
    primary = {member for key,member in prov['dependencies'].items() if re.fullmatch(r'st\d*', key)}
    rows = [s for s in ir['states'] if s['number'] == number]
    row, = [r for r in rows if r['file'] in primary]
    require(all(r is row or r['file'] == prov['dependencies'].get('stcommon') for r in rows),
            'unproved intro ownership')
    return row


def body(ir, prov, number, sounds):
    row = select(ir, prov, number)
    header = dict(row['entries'])
    require(len(row['entries']) == 4 and header == dict(type='S', ctrl='0', anim=str(number), velset='0,0'),
            'unproved stationary intro')
    action, = [a for a in ir['actions'] if a['action'] == number]
    ticks = [f['time'] for f in action['frames']]
    require(ticks and min(ticks)>0 and not action['collisions'] and action['loop_start'] is None, 'unsupported intro AIR')
    return dict(state=number, animation=int(header['anim']), durations=ticks, line=row['line'],
                owner=ir['sourceFiles'][row['file']], controllers=[site(c,sounds) for c in row['controllers']])


def common_entry(sources, ir):
    require(not any(r['number']==5900 for r in ir['states']), 'shadowed public 5900')
    lines = [v.strip().lower().replace(' ', '') for v in sources.native_common.text.splitlines()[987:999]]
    require(lines == ['[statedef5900;type:s;]', '', 'ifroundsexisted=0{', 'varrangeset{value:0}',
                      'varrangeset{fvalue:0}', '}', 'remappal{source:1,1;dest:1,palno}', 'ifroundno=1{',
                      'changestate{value:190}', '}', 'changestate{value:0}'], 'unproved public entry')
    return dict(state=5900, owner=PINS[FILE], line=988, controllers=[
        dict(line=991, kind='varrangeset', bank=0), dict(line=992, kind='varrangeset', bank=1),
        dict(line=994, kind='remappal', source=[1,1], dest=[1,1]),
        dict(line=996, kind='changestate', target=190)])


def host_proof(ir, prov, peer):
    # The host evaluates its own state 190 in the regular battle program.
    row = select(ir, prov, 190)
    for c in row['controllers']:
        if c['type'] != 'changestate':
            continue
        fields = dict(c['entries'])
        require(fields.get('triggerall') == 'Time = [0,1]', 'unproved host selection')
        for k, v in c['entries']:
            if not re.fullmatch(r'trigger\d+', k):
                continue
            m = re.fullmatch(r'Enemy,Name = "([^"]+)"(?: && Enemy,AuthorName = "([^"]+)")?', v, re.I)
            require(m and v.isascii(), 'unsupported host name')
            if m[1].lower() == peer['name'].lower() and (not m[2] or m[2].lower()==peer['author'].lower()):
                require(fields['value']=='193', 'wrong reciprocal intro')
                return dict(owner=ir['sourceFiles'][row['file']], line=c['line'], group=int(k[7:]), target=193)
    raise ValueError('missing reciprocal intro')


def compile_mixed(archives: Path, engine: Path):
    pins = {**PINS, 'src/sound.go': '8648f1a497f1e2795b83f740de58e204b77152fbe386629247b17178a3b75925'}
    for member, digest in pins.items():
        require(sha256((engine/member).read_bytes()).hexdigest()==digest, 'unverified opening engine')
    paths = {sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}
    peer, host = paths[PEER], paths[PACKS['CloneZero2000']]
    src, air, missing, prov = archive_inputs(peer, ikemen_root=engine)
    require(not missing, 'missing peer sources')
    ir = build_ir(src, air)
    session = compile_neutral(src, air, prov, normal200=True, contact200=True, settle200=True,
                              recover200=True, session200=True, ikemen_root=engine)
    # The admitted Q63 receiver uses -3 site 3177 on a High/Light
    # contact. Either modulo result must resolve in this same owner's SND.
    sounds = {(10, 0), (10, 1)}
    bodies = [body(ir, prov, number, sounds) for number in (190,192)]
    peer_id = identity(peer, prov, sounds)
    # Q63 hashes decoded AIR text. This isolated archive also retains the
    # original member hash, even if the text required a legacy codec.
    require(session['airSha256']==sha256(air.encode('utf-8')).hexdigest(),
            'receiver AIR text drift')
    hsrc, hair, missing, hp = archive_inputs(host)
    require(not missing, 'missing host sources')
    hir = build_ir(hsrc, hair)
    hs = set()
    hbody = body(hir, hp, 193, hs)
    host_id = identity(host, hp, hs)
    require(peer_id['name'].isascii() and host_id['name'].isascii(), 'unverified case folding')
    sites = [c for c in bodies[0]['controllers'] if c['kind']=='changestate']
    for c in sites:
        require(c['all']==[dict(test='time',value=0)], 'unproved first-tick switch')
        for n, group in enumerate(c['groups'], 1):
            g, = group
            require(g['test']=='names', 'expected rival name')
            if g['p2'].lower()==host_id['name'].lower():
                require(c['effect']['target']==192, 'wrong peer intro')
                return dict(scope='single-first-round-mixed-intro-v1', peer=peer_id, host=host_id,
                            sessionSha256=sha256(encode(session)).hexdigest(), entry=common_entry(src,ir),
                            bodies=bodies+[hbody], p4Present=False, palNo=1, roundNo=1, roundsExisted=0,
                            peerSwitch=dict(line=c['line'],group=n,target=192), hostSwitch=host_proof(hir,hp,peer_id))
    raise ValueError('missing peer intro')
