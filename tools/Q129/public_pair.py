"""Bind two real first-round selectors to the same owners as the Q63 session."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent/'Q127'))
from opening import ROOT, SYSTEM, PIN, delayed_entry, selection
from mugen_importer.expressions import parse_expression
from mixed_opening import PEER, archive_inputs, build_ir, body, identity, common_entry, encode, require

SESSIONS = ('d75e83a6b9bdb50dac77dbac8abd0afdc70e0009743ab4c789354f991b9fe896',
            'ad68574e2fe44ebdb309736bcb68c336e1533f07412dc1bc71026704ec85023a')


def read_session(path, index):
    data = path.read_bytes()
    require(sha256(data).hexdigest()==SESSIONS[index], 'unknown public session')
    return json.loads(data)


def requests(program):
    for state in program['states']:
        for c in state['controllers']:
            if c['kind']=='playsnd' and c['effect']:
                p=c['effect']
                for offset in range(p.get('randomModulo',1)):
                    yield p['group'],p['sample']+offset


def direct_entry(path, engine, program):
    src, air, missing, prov = archive_inputs(path,ikemen_root=engine,act_request='1')
    require(not missing and prov['zipSha256']==PEER, 'unverified direct owner')
    ir = build_ir(src,air)
    entry = common_entry(src,ir)
    sounds = set(requests(program))
    first = body(ir,prov,entry['controllers'][-1]['target'],sounds)
    final = first['controllers'][-1]
    require(final['kind']=='changestate' and final['effect']['target']==0 and
            final['groups']==[[dict(test='animtime',value=0)]], 'unproved direct exit')
    state, = [r for r in program['states'] if r['state']>0]
    hit, = [c for c in state['controllers'] if c['kind']=='hitdef']
    m=re.fullmatch(r'[Ss](\d+),\s*(\d+)',hit['effect']['payload']['hitsound'])
    require(m and not any(k=='hitsound.channel' for row in ir['otherSections']
            for k,v in row['entries']), 'unbound hit channel')
    group,sample=map(int,m.groups())
    sounds.add((group,sample))
    cue=dict(state=state['state'],line=hit['line'],group=group,sample=sample,channel=-1)
    return dict(entry=entry,sessionSha256=SESSIONS[1],host=identity(path,prov,sounds),
                p4Present=False,roundNo=1,roundsExisted=0,peerSwitch=dict(line=final['line'],group=1,target=0),
                bodies=[first],contacts=[cue],noBarSite=0,overlay=[],meter=[],palettes=[selection(src,air)])


def compile_pair(archives,engine,subject,peer):
    def path(pin):
        p, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==pin]
        return p
    a,b=path(PIN),path(PEER)
    first,second=read_session(subject,0),read_session(peer,1)
    delayed=delayed_entry(a,engine,[first],SESSIONS[0])
    direct=direct_entry(b,engine,second)
    palettes=[delayed.pop('palette')]
    for slot in range(2,13):
        src,air,missing,prov=archive_inputs(a,ikemen_root=engine,act_request=str(slot))
        require(not missing and prov['definitionSha256']==first['definitionSha256'], 'changed palette owner')
        palettes.append(selection(src,air))
    cues=set(map(tuple,delayed['host']['sounds'])) | set(requests(first))
    # A reachable voice controller requests a missing sample. Keep its
    # request and prove absence separately, never claim a playable sample.
    absent={(0,99)}
    require(absent<=cues, 'missing voice request drift')
    delayed['host']=identity(a,prov,cues-absent,absent=absent)
    delayed['missingSounds']=sorted(absent)
    guard=parse_expression('roundstate = 0 && PalNo > 6').document()
    mode, = [c for r in first['states'] if r['state']==-2 for c in r['controllers']
             if c['kind']=='varset' and (c['effect'] or {}).get('slot')==5
             and not c['all'] and c['groups']==[[guard]]]
    require(mode['effect']['expression']==parse_expression('1').document(), 'unknown pre-reset effect')
    delayed['preResetWrite']=dict(line=mode['line'], slot=mode['effect']['slot'])
    delayed['palettes']=palettes
    for key in ('palNo','scope','systemSha256','dependencyClosed','finalLinked'):
        del delayed[key]
    for own,other,session,path_ in ((delayed,direct,first,a),(direct,delayed,second,b)):
        host=own['host']
        require(all(host[k]==session[k] for k in ('archiveSha256','definitionSha256')) and
                all(p['slot']==i and p['sffSha256']==host['spriteSha256']
                    for i,p in enumerate(own['palettes'],1)), 'wrong palette/session owner')
        rival=other['host']['name']
        require(rival.isascii() and not any(g['p2'].lower()==rival.lower()
                for c in own['bodies'][0]['controllers'] for group in c['groups']
                for g in group if g['test']=='names'), 'unproved rival branch')
        src,air,_,_=archive_inputs(path_,ikemen_root=engine)
        hit,=[c for state in session['states'] if state['state']>0
              for c in state['controllers'] if c['kind']=='hitdef']
        payload=hit['effect']['payload']
        require(re.fullmatch(r'[Ss]\d+',payload['sparkno']), 'foreign spark')
        spark=int(payload['sparkno'][1:])
        action,=[act for act in build_ir(src,air)['actions'] if act['action']==spark]
        times=[f['time'] for f in action['frames']]
        require(times and min(times)>0 and action['loop_start'] is None and not action['collisions'],
                'unproved contact presentation')
        x,y=map(int,payload['sparkxy'].split(','))
        own['spark']=dict(animation=spark,durations=times,x=x,y=y)
        remap,=[c for c in own['entry']['controllers'] if c['kind']=='remappal']
        require(remap.pop('dest')==[1,1], 'unknown root palette')
        remap['dest']=[1,'palno']
    return encode(dict(scope='public-pair-first-round-v1',systemSha256=SYSTEM,
                       roots=[delayed,direct],dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    p=argparse.ArgumentParser()
    for key in ('archives','engine','subject','peer','out'):
        p.add_argument('--'+key,type=Path,required=True)
    args=p.parse_args()
    require(not any(args.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,args.engine,args.archives)),
            'private output only')
    raw=compile_pair(args.archives,args.engine,args.subject,args.peer)
    with args.out.open('xb') as stream:
        stream.write(raw)
    print('pair',sha256(raw).hexdigest())
