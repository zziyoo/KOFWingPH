"""Private first-to-two lifecycle extension. No trajectories or asset bytes."""
from collections import Counter
from hashlib import sha256
from pathlib import Path
import argparse
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/Q69'))
from mixed_opening import PACKS, PEER, PINS, archive_inputs, build_ir, common_entry, identity, require, select
from owned_battle import select_positive
from owned_root import encode
from mugen_importer.sff import read_sff

ENGINE = {**PINS,
          'src/common.go':'1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b',
          'src/system.go':'cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1',
          'src/fightscreen.go':'17270a350289e504b06ca37c3ddf5963c37924717f29a9fe25ed7426036a886a',
          'src/rect.go':'21e1c81fa7f2daccb673653c6f7d7aa01fe24c6195f89f1250abfe38d8ef2a87',
          'src/bytecode.go':'919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8'}


def clock(engine):
    for key,pin in ENGINE.items():
        src=engine/key
        require(src.resolve().is_relative_to(engine.resolve()) and sha256(src.read_bytes()).hexdigest()==pin,
                'unexpected match source '+key)
    screen=(engine/'src/fightscreen.go').read_text().split('func newFightScreenRound(',1)[1].split('\n}',1)[0]
    fade=(engine/'src/rect.go').read_text().split('func newFade()',1)[1].split('\n}',1)[0]
    def field(text,k):
        value, = re.findall(r'^\s*'+k+r':\s*(\d+),',text,re.M)
        return int(value)
    # Same explicit headless start/ctrl and no time-out as Q74. Read
    # the *post*-round clocks and default empty fade from fixed code.
    return dict(start=2,control=2,firstTo=2,fade=field(fade,'time'),slow=field(screen,'slow_time'),
                **{k:field(screen,'over_'+k) for k in ('waittime','hittime','wintime','forcewintime','time')})


def flash(ir,prov):
    state, = [s for s in ir['states'] if s['number']==-2]
    spawn, = [c for c in state['controllers'] if c['type']=='helper' and dict(c['entries']).get('id')=='12000']
    d = dict(spawn['entries'])
    require([v for k,v in spawn['entries'] if k=='triggerall']==['WinKO > 0','P2Life = 0'] and
            d['trigger1']=='NumHelper(12000) = 0' and d['type'].lower()=='helper' and
            d['id']==d['stateno'] and d['pos']=='0,0' and d['postype']=='P1' and d['facing']=='-1' and
            d['sprpriority']=='-1' and d['helpertype']=='Normal' and d['keyctrl']=='0' and
            d['ignorehitpause']==d['ownpal']=='1' and d['pausemovetime']==d['supermovetime']=='2147483647',
            'unproved KO helper')
    body=select(ir,prov,int(d['stateno']))
    header=dict(body['entries'])
    require(header==dict(type='A',movetype='I',physics='N',anim='9999'),'unproved flash body')
    air,=[a for a in ir['actions'] if a['action']==int(header['anim'])]
    require(not air['collisions'] and len(air['frames'])==1 and air['frames'][0]['time']==-1,
            'unproved held flash AIR')
    rows=[]
    for site in body['controllers']:
        fields=dict(site['entries'])
        triggers=[v.lower().replace(' ','') for k,v in site['entries'] if k=='trigger1']
        if site['type']=='envcolor':
            require(fields['under']==fields['ignorehitpause']=='1' and len(fields)==6 and
                    len(site['entries'])==5+len(triggers),'unsupported flash timing')
            if len(triggers)==2:
                until, = re.fullmatch(r'time<(\d+)',triggers[0]).groups()
                mod,residue = re.fullmatch(r'timemod=(\d+),(\d+)',triggers[1]).groups()
                test=dict(until=int(until),mod=int(mod),residue=int(residue))
            else:
                at, = re.fullmatch(r'time=(\d+)',triggers[0]).groups()
                test=dict(at=int(at))
            rows.append(dict(line=site['line'],kind=site['type'],test=test,
                             rgb=list(map(int,fields['value'].split(','))),time=int(fields['time'])))
        else:
            require(site['type']=='destroyself' and triggers==['roundstate!=[2,4]'] and
                    len(site['entries'])==2,'unknown flash controller')
            rows.append(dict(line=site['line'],kind=site['type'],first=2,last=4))
    require([r['kind'] for r in rows]==['envcolor']*3+['destroyself'],'wrong flash schedule')
    return dict(owner=ir['sourceFiles'][body['file']],line=spawn['line'],id=int(d['id']),
                state=body['number'],anim=air['action'],facing=int(d['facing']),priority=int(d['sprpriority']),
                controllers=rows)


def spark_tracks(ir,sprites,foreign):
    # HitDef S-prefixed sparks use the attacker's own AIR, including
    # missing sprite references. A missing graphic does not erase its tick.
    choices=set()
    for number in (200,201 if foreign else 205):
        state, = [row for row in ir['states'] if row['number']==number]
        hit, = [dict(c['entries']) for c in state['controllers'] if c['type']=='hitdef']
        choices.add(tuple(int(re.fullmatch(r'[Ss](\d+)',hit[k]).group(1))
                          for k in ('sparkno','guard.sparkno')))
    hit,guard=choices.pop()
    require(not choices and hit!=guard,'unlinked alternate spark')
    result=[]
    for number in (hit,guard):
        air, = [a for a in ir['actions'] if a['action']==number]
        frames=air['frames']
        require(frames and not air['collisions'] and air['loop_start'] is None and
                all(f['time']>0 and sprites[f['group'],f['image']]<=1 for f in frames),
                'unverified spark lifetime or duplicate sprite')
        missing=[[f['group'],f['image']] for f in frames if sprites[f['group'],f['image']]==0]
        result.append(dict(action=number,guard=number==guard,
                           durations=[f['time'] for f in frames],missing=missing))
    return result


def participant(path,engine,foreign):
    source,air,missing,prov=archive_inputs(path,ikemen_root=engine if foreign else None)
    require(not missing,'missing source dependency')
    ir=build_ir(source,air)
    stats, = [dict(row['entries']) for row in ir['otherSections']
              if row['title']=='data' and row['file']==ir['sourceInfo']['characterCnsMember']]
    require(stats['ko.echo']=='0' and stats['floatpersistindex']=='40','unknown KO echo or floats')
    sprites=Counter((s.group,s.image) for s in read_sff(source.sprite_source[1]))
    result=dict(sparks=spark_tracks(ir,sprites,foreign),resources=identity(path,prov,{(11,0)} if foreign else set()),
                persist=int(stats['intpersistindex']),life=int(stats['life']))
    if foreign:
        # common_entry checks all source lines through the unconditional
        # ChangeState to 0. Round 2 skips both resets and the intro branch.
        entry=common_entry(source,ir)
        remap, = [c for c in entry['controllers'] if c['kind']=='remappal']
        result.update(returnEntry=[remap,dict(line=998,kind='changestate',target=0)],koSound=[11,0])
    else:
        entry,_=select_positive(ir,prov['dependencies'],5900)
        require([dict(c['entries'])['trigger1'].lower().replace(' ','') for c in entry['controllers']]
                ==['roundsexisted=0']*3+['roundno=1'],'unproved owned second entry')
        body=flash(ir,prov)
        air, = [a for a in ir['actions'] if a['action']==body['anim']]
        body['missing']=[[f['group'],f['image']] for f in air['frames'] if not sprites[f['group'],f['image']]]
        result.update(heldEntry=entry['number'],flash=body)
    return result


def compile_match(archives,engine):
    def single(pin):
        path,=[p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==pin]
        return path
    return dict(scope='two-human-source-match-v1',engine=ENGINE,timing=clock(engine),
                owned=participant(single(PACKS['CloneZero2000']),engine,False),
                peer=participant(single(PEER),engine,True),dependencyClosed=False,finalLinked=False)


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    for arg in ('archives','engine','out'):
        parser.add_argument('--'+arg,type=Path,required=True)
    a=parser.parse_args()
    require(not a.out.resolve().is_relative_to(ROOT),'private output must stay outside worktree')
    data=encode(compile_match(a.archives,a.engine))
    a.out.parent.mkdir(exist_ok=True,parents=True)
    with a.out.open('xb') as stream:
        stream.write(data)
    print('match',sha256(data).hexdigest())
