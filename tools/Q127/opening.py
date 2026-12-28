"""Resolve an actual first-round selector and a non-attacking intro before a public 0/20 session."""
import argparse
from hashlib import sha256
from pathlib import Path
import json
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT/'tools/Q69'), str(ROOT/'tools/Q50'), str(ROOT/'tools/Q124')]
from mixed_opening import archive_inputs, build_ir, common_entry, encode, guard, identity, require, select, site
from product import PIN
from birth import selection

SESSION = '82d7c36c12ee3a18c21b4770924763e7e235277d26e8bacee9721d7c490dfc65'
SYSTEM = 'cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1'


def lower(c, sounds):
    # Preserve eager | and distinguish the absent fourth player. Q69's
    # separate || selector keeps its original dialect and fingerprints.
    if c['type'] == 'changestate' and any('p2name' in v.lower() for k, v in c['entries']):
        groups = []
        for k, v in c['entries']:
            if k == 'type':
                require(v.lower() == 'changestate', 'wrong selector')
            elif k == 'value':
                require(v.isdigit(), 'dynamic selection')
            else:
                m = re.fullmatch(r'p2name\s*=\s*"([^"]+)"\s*\|\s*p4name\s*=\s*"([^"]+)"', v, re.I)
                require(m and v.isascii() and k == 'trigger'+str(len(groups)+1), 'unproved rival test')
                groups.append([dict(test='names', p2=m[1], p4=m[2])])
        require(groups and len(c['entries']) == len(groups)+2, 'incomplete rival selection')
        return dict(line=c['line'], kind=c['type'], all=[], groups=groups,
                    effect=dict(target=int(dict(c['entries'])['value'])))
    if c['type'] == 'explod':
        f = dict(c['entries'])
        require(len(f) == len(c['entries']) and f.pop('type').lower() == 'explod', 'duplicate intro field')
        test = guard(f.pop('trigger1'))
        animation = int(f.pop('anim'))
        require(test['test']=='animelem' and
                f == dict(postype='P1',pos='0, 0',bindtime='-1',sprpriority='5',ownpal='1'),
                'unsupported cut-in binding')
        return dict(line=c['line'],kind=c['type'],all=[],groups=[[test]],
                    effect=dict(animation=animation,bind=-1,priority=5,ownPal=True))
    if c['type'] == 'playsnd':
        c = dict(c,entries=[(k,v.upper() if k=='value' else v) for k,v in c['entries']])
    return site(c,sounds)


def compile_opening(path, engine, session):
    raw=session.read_bytes()
    require(sha256(raw).hexdigest()==SESSION, 'foreign session')
    return delayed_entry(path, engine, json.loads(raw)['profiles'], SESSION)


def delayed_entry(path, engine, profiles, session_sha):
    require(sha256((engine/'src/system.go').read_bytes()).hexdigest()==SYSTEM, 'unknown countdown')
    src, air, missing, prov = archive_inputs(path,ikemen_root=engine,act_request='1')
    require(not missing and prov['zipSha256']==PIN, 'unknown source')
    ir = build_ir(src,air)
    entry = common_entry(src,ir)
    sounds, bodies = set(), []
    def durations(n):
        a, = [a for a in ir['actions'] if a['action']==n]
        ticks = [f['time'] for f in a['frames']]
        require(ticks and min(ticks)>0 and a['loop_start'] is None and
                (n==0 or not a['collisions']), 'unverified presentation AIR')
        return ticks
    def body(n):
        row = select(ir,prov,n)
        header = dict(row['entries'])
        anim = int(header['anim'])
        require(len(row['entries'])==4 and header==dict(type='S',ctrl='0',anim=str(anim),velset='0,0'),
                'unproved intro state header')
        return dict(state=n,animation=anim,durations=durations(anim),line=row['line'],
                    owner=ir['sourceFiles'][row['file']],controllers=[lower(c,sounds) for c in row['controllers']])
    switch = body(entry['controllers'][-1]['target'])
    exit_site = switch['controllers'][-1]
    require(exit_site['groups']==[[dict(test='time',value=1)]] and not exit_site['all'] and
            all(g[0]['test']=='names' for s in switch['controllers'][:-1] for g in s['groups']),
            'unverified first-round selector')
    nxt = exit_site['effect']['target']
    bodies = [switch,body(nxt)]
    effect, = [c['effect'] for c in bodies[1]['controllers'] if c['kind']=='explod']
    # The private session already owns both ordered HitDef bodies.
    # Bind each contact cue to the same SND and to the source site.
    contacts = []
    for profile in profiles:
        state, = [r for r in profile['states'] if r['state'] >= 0]
        hit, = [c for c in state['controllers'] if c['kind']=='hitdef']
        value=hit['effect']['payload']['hitsound']
        match=re.fullmatch(r'[Ss](\d+),(\d+)',value)
        require(match and not any(k=='hitsound.channel' for row in ir['otherSections']
                for k,v in row['entries']), 'unverified hit sound channel')
        group,sample=map(int,match.groups())
        sounds.add((group,sample))
        contacts.append(dict(state=state['state'],line=hit['line'],group=group,sample=sample,channel=-1))
    host = identity(path,prov,sounds)
    require(not any(g[0]['p2'].lower()==host['name'].lower()
                    for c in switch['controllers'][:-1] for g in c['groups']), 'rival branch outside scope')
    globals_, = [s for s in ir['states'] if s['number']==-2]
    flag, = [c for c in globals_['controllers'] if c['type']=='assertspecial' and
             dict(c['entries']).get('flag','').lower()=='nobardisplay']
    return dict(scope='public-first-round-session-v1',sessionSha256=session_sha,systemSha256=SYSTEM,
                host=host,p4Present=False,palNo=1,roundNo=1,roundsExisted=0,palette=selection(src,air),
                entry=entry,peerSwitch=dict(line=exit_site['line'],group=1,target=nxt),bodies=bodies,
                contacts=contacts,noBarSite=flag['line'],overlay=durations(effect['animation']),meter=durations(6000),
                dependencyClosed=False,finalLinked=False)


if __name__ == '__main__':
    p = argparse.ArgumentParser()
    for k in ('engine','archives','session','out'):
        p.add_argument('--'+k,type=Path,required=True)
    a = p.parse_args()
    require(not any(a.out.resolve().is_relative_to(folder.resolve()) for folder in (ROOT,a.engine,a.archives)),
            'private output only')
    path, = [z for z in a.archives.glob('*.zip') if sha256(z.read_bytes()).hexdigest()==PIN]
    raw = encode(compile_opening(path,a.engine,a.session))
    with a.out.open('xb') as stream:
        stream.write(raw)
    print('opening',sha256(raw).hexdigest())
