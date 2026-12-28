"""Build a private, explicitly selected extension of the mixed first-round graph."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path

from duel_normals import require
from owned_battle import PACKS, ROOT, archive_inputs, build_ir, encode
from mixed_opening import PEER, compile_neutral
from duel_contact import compile_contact
from low_guard import compile_guard as owned_guard
from peer_guard import compile_guard as public_guard


def inputs(ir):
    expected = dict(holdfwd='/$F', holdback='/$B', holddown='/$D', FF='F, F', BB='B, B', x='x')
    linked = {}
    for row in ir['commands']:
        fields=dict(row['entries'])
        name = fields['name'].strip('"')
        if name in ('holdx','hold_x'):
            expected[name]='/$x'
        if name in ('fwd','back','down'):
            expected[name]={'fwd':'F', 'back':'B', 'down':'D'}[name]
        if name not in expected:
            continue
        require(name not in linked and fields['command']==expected[name] and fields['time']==('10' if name in ('FF','BB') else '1')
                and fields.get('buffer.time','1')=='1', 'unsupported basic command')
        linked[name] = dict(line=row['line'], token=fields['command'], time=int(fields['time']))
    require(set(linked)==set(expected) and len(set(linked)&{'holdx','hold_x'})==1,'missing basic command')
    return dict(owner=ir['sourceFiles'][ir['sourceInfo']['commandMember']], keys=linked)


def compile_session(archives, engine):
    paths = {sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}
    own, air, missing, _ = archive_inputs(paths[PACKS['CloneZero2000']])
    require(not missing, 'missing owned graph')
    ir = build_ir(own,air)
    state, = [s for s in ir['states'] if s['number']==-1]
    site, = [c for c in state['controllers'] if c['type']=='changestate' and dict(c['entries']).get('value')=='205']
    require([(k,v) for k,v in site['entries'] if k!='type' and not k.startswith('trigger')]==[('value','205')],
            'unproved near normal entry')
    peer, text, missing, prov = archive_inputs(paths[PEER],ikemen_root=engine)
    require(not missing, 'missing public graph')
    def profile(n):
        return compile_neutral(peer,text,prov,normal200=True,contact200=True,settle200=True,
                               recover200=True,session200=True,attack230=n==230,attack201=n==201,ikemen_root=engine)
    profiles = [profile(n) for n in (200,230,201)]
    q49 = dict(actualNormalSet='two-far-one-near-session-v1',profiles=profiles)
    require(sha256(encode(q49)).hexdigest()=='3e69bd93e2cf4c7e3a00e6fa87fa6b5088cc9ab4ea8d434898e9c45cdc4514ee'
            and sha256(encode(profiles[0])).hexdigest()=='ad68574e2fe44ebdb309736bcb68c336e1533f07412dc1bc71026704ec85023a',
            'actual near/far profile drift')
    return dict(scope='two-library-ground-session-v1', ownedInput=inputs(ir), peerInput=inputs(build_ir(peer,text)),
                link=dict(line=site['line'],target=int(dict(site['entries'])['value'])), nearProfile=profiles[2],
                contact=compile_contact(archives,engine), ownedGuard=owned_guard(archives,engine),
                peerGuard=public_guard(archives,engine),dependencyClosed=False,finalLinked=False)


def generate(archives,engine,out):
    require(not out.resolve().is_relative_to(ROOT) and not out.exists(),'fresh output outside the worktree required')
    data=encode(compile_session(archives,engine))
    out.parent.mkdir(exist_ok=True,parents=True)
    with out.open('xb') as f:
        f.write(data)
    print('session',sha256(data).hexdigest())


if __name__=='__main__':
    p=ArgumentParser()
    for name in ('archives','engine','out'):
        p.add_argument('--'+name,type=Path,required=True)
    a=p.parse_args()
    generate(a.archives,a.engine,a.out)
