"""Optional source-bound vertical jump normal, limited to a proved horizontal miss.

No collision payment, opponent motion, guard action or late cancel is authorized.
"""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/Q69'))
from jump import ENGINE, PACKS, archive_inputs, build_ir, compile_jump, encode, expr, identity, require
from jump import ROOT as SOURCE_ROOT
from mixed_opening import PEER, select
from mixed_contact import _role, compile_library
from owned_normal import _pair
from mugen_importer.sff import read_sff
from mugen_importer.state200 import collision_boxes

JUMP = '3f684bd140b83c07ad6038b28404274dac1adf12a7bcfd0499111a936ed66335'


def _fields(entries):
    data = dict(entries)
    require(len(data)==len(entries), 'duplicate air normal field')
    return data


def _inputs(ir):
    member = ir['sourceInfo']['commandMember']
    keys = {}
    for row in ir['commands']:
        fields = dict(row['entries'])
        name = fields['name'].strip('"')
        token = fields['command']
        if name not in ('up','holdup','x','holdx'):
            # The admitted tape is one vertical press, release, then a
            # single isolated x edge. No lateral direction or second edge.
            if re.fullmatch(r'[xU/+$ ~0-9,>]+',token):
                parts = token.split(',')
                require(len(parts)>=18 and len(set(parts))==1 and parts[0] in ('x','U') and fields['time']=='0',
                        'unproved additional air command')
            continue
        require(name not in keys and row['file']==member and len(row['entries'])==3 and
                token=={'up':'U','holdup':'/$U','x':'x','holdx':'/$x'}[name] and fields['time']=='1',
                'unproved air command')
        keys[name] = dict(line=row['line'],token=token,time=int(fields['time']))
    require(len(keys)==4, 'incomplete air commands')
    minus, = [s for s in ir['states'] if s['number']==-1]
    row, = [c for c in minus['controllers'] if c['type']=='changestate' and dict(c['entries']).get('value')=='600']
    require(row['line']==990 and minus['file']==row['file']==member and
            [k for k,v in row['entries']]==['type','value']+['triggerall']*6+['trigger1'],
            'unproved air normal selection')
    all_ = [expr(v) for k,v in row['entries'] if k=='triggerall']
    group = [expr(v) for k,v in row['entries'] if k=='trigger1']
    require(all_==[expr(t) for t in ('command="x"','roundstate=2','statetype=A','stateno!=105',
                                     'vel x=0','!var(59)')] and group==[expr('ctrl')],
            'unsupported air normal predicates')
    return (dict(owner=ir['sourceFiles'][member],keys=keys),
            dict(line=row['line'],target=int(dict(row['entries'])['value']),all=all_,groups=[group]))


def _hit(data, sounds):
    result = {}
    for key,expected in (('attr','a,na'),('animtype','light'),('air.animtype','back'),('ground.type','high'),
                         ('guardflag','h'),('hitflag','maf')):
        actual = data.pop(key).lower().replace(' ','')
        require(actual==expected,'unproved airborne HitDef category')
        result[key] = actual
    priority = re.fullmatch(r'([1-7]),\s*hit',data.pop('priority'),re.I)
    require(priority and int(priority[1])==4,'unproved air normal priority')
    result['priority'] = int(priority[1])
    for key in ('sparkno','guard.sparkno'):
        item = data.pop(key)
        require(re.fullmatch(r'[sS]\d+',item),'unproved air spark ownership')
        result[key] = int(item[1:])
    for key in ('sparkxy','hitsound','guardsound','pausetime','guard.pausetime','air.velocity','getpower','givepower'):
        result[key] = _pair(data.pop(key),sound=key.endswith('sound'))
        if key.endswith('sound'):
            sounds.add(tuple(result[key]))
    # All authored numeric expressions remain executable. Only the normal
    # root bank (vars 5,9,12,13 = 0 and fvar 1 = 1) is admitted by the host.
    expressions = ('damage','ground.slidetime','ground.hittime','guard.ctrltime','air.hittime',
                   'ground.velocity','ground.cornerpush.veloff','guard.cornerpush.veloff',
                   'air.cornerpush.veloff','yaccel','id')
    require(set(data)==set(expressions),'unknown airborne HitDef operand')
    for key in expressions:
        result[key] = expr(data[key])
    require(result['damage']==expr('ceil((10+var(5))*fvar(1)*1000/145)') and
            result['ground.velocity']==expr('-5.75-(var(12)||var(13))*1.35') and
            all(result[k]==expr(v) for k,v in (
                ('ground.slidetime','9'),('ground.hittime','9'),('guard.ctrltime','9'),('air.hittime','60'),
                ('ground.cornerpush.veloff','0'),('guard.cornerpush.veloff','0'),
                ('air.cornerpush.veloff','0'),('yaccel','.55'),('id','600'))) and
            result['pausetime']==[11,11] and result['guard.pausetime']==[11,9] and
            result['air.velocity']==[-4,-7] and result['getpower']==[62,62] and result['givepower']==[20,20],
            'unverified air normal payload')
    return result


def _body(ir, prov, sounds):
    row = select(ir,prov,600)
    header = _fields(row['entries'])
    require(header==dict(type='A',physics='A',movetype='A',poweradd='0',ctrl='0',anim='600',sprpriority='2'),
            'unproved air normal body')
    schedule = [('attackdist',[],['AnimElem = 4, >= 0']),('playsnd',['Random%2 = 1'],['AnimElem = 1']),
                ('playsnd',[],['AnimElem = 1']),('hitdef',[],['!var(9)','Time = 0'])]
    sites = []
    for c,(kind,guards,group) in zip(row['controllers'],schedule,strict=True):
        require(c['type']==kind and c['file']==row['file'] and
                c['line']>(sites[-1]['line'] if sites else row['line']), 'air normal source order drift')
        triggers = [(k,expr(v)) for k,v in c['entries'] if k.startswith('trigger')]
        require(triggers==[('triggerall',expr(t)) for t in guards]+[('trigger1',expr(t)) for t in group],
                'unproved air normal evaluation order')
        fields = _fields([(k,v) for k,v in c['entries'] if not k.startswith('trigger')])
        require(fields.pop('type').lower()==kind,'air controller type drift')
        if kind=='attackdist':
            require(fields=={'value':'0'}, 'unknown guard-distance update')
            effect = dict(value=expr(fields['value']))
        elif kind=='playsnd':
            require(set(fields)=={'value'}, 'unproved sound modifier')
            g,n = _pair(fields['value'],sound=True)
            sounds.add((g,n))
            effect = dict(group=g,sample=n,channel=-1)
        else:
            effect = _hit(fields,sounds)
        sites.append(dict(line=c['line'],kind=kind,all=[e for k,e in triggers if k=='triggerall'],
                          groups=[[e for k,e in triggers if k=='trigger1']],persistent=1,
                          ignoreHitPause=False,effect=effect))
    return dict(state=row['number'],line=row['line'],owner=ir['sourceFiles'][row['file']],
                header=header,controllers=sites)


def _track(ir, sprites, n, *, spark=False):
    row, = [a for a in ir['actions'] if a['action']==n]
    frames = row['frames']
    times = [f['time'] for f in frames]
    require(row['loop_start'] is None and times and all(0<t<=600 for t in times[:-1]) and
            (times[-1]==-1 if n==600 else 0<times[-1]<=600) and
            all(not f['flip'] and f['x']==f['y']==0 and sprites[f['group'],f['image']]==1 for f in frames)
            and all(re.match('clsn[12]',c['source'],re.I) for c in row['collisions']),
            'unproved air animation, transform or sprite')
    track = dict(action=n,durations=times,frames=[dict(group=f['group'],image=f['image']) for f in frames])
    if spark:
        require(not row['collisions'],'interactive air spark')
        return track
    attack,hurt = (collision_boxes(row,i,normalize_edges=True) for i in (1,2))
    require(len(attack)==len(hurt)==len(times) and all(hurt) and
            (not any(attack) if n==0 else list(map(bool,attack))==[False,True,True,False]) and
            all(-320<=l<r<=320 and -320<=t<b<=320 for layer in (attack,hurt)
                for frame in layer for l,t,r,b in frame),'unverified air collision track')
    return dict(**track,attack=attack,hurt=hurt)


def _sprites(source):
    require(source.sprite_source,'missing source sprite bank')
    return Counter((s.group,s.image) for s in read_sff(source.sprite_source[1]))


def _target(path, engine):
    source,air,missing,prov = archive_inputs(path,ikemen_root=engine)
    require(not missing and prov['zipSha256']==PEER and source.native_common.collision_system_source,
            'missing stationary target')
    ir = build_ir(source,air)
    library = compile_library(source,air,ir,standing_only=True)
    winner, = [r['winner'] for r in library['shadowed'] if r['state']==0]
    idle = select(ir,prov,0)
    require(idle['file']==winner['file'] and idle['line']==winner['line'] and
            _fields(idle['entries'])==dict(type='S',physics='S',sprpriority='0') and
            [c['type'] for c in idle['controllers']]==['changeanim','velset','velset','changestate'],
            'unproved receiver standing body')
    track = _track(ir,_sprites(source),0)
    role = _role(ir,prov,idle,track,'hurt')
    # The runtime must also verify the actual owner, standing action and
    # stationary root each tick. Guard, turning and walking are outside scope.
    return dict(archiveSha256=role['archiveSha256'],definitionSha256=role['definitionSha256'],
                owner=role['stateSha256'],airSha256=role['airSha256'],cnsSha256=role['cnsSha256'],
                spriteSha256=sha256(source.sprite_source[1]).hexdigest(),state=idle['number'],line=idle['line'],
                role=winner['role'],posture='S',velocityX=0,groundFront=role['constants']['front'],air=track)


def compile_air(archives: Path, engine: Path) -> dict:
    # Reuse the authenticated vertical motion and its fixed landing/return.
    jump = compile_jump(archives,engine)
    require(sha256(encode(jump)).hexdigest()==JUMP,'unreviewed vertical trajectory')
    paths = {}
    for p in archives.glob('*.zip'):
        digest=sha256(p.read_bytes()).hexdigest()
        if digest in (PACKS['CloneZero2000'],PEER):
            require(digest not in paths,'ambiguous air participant')
            paths[digest]=p
    require(len(paths)==2,'missing air participant')
    path = paths[PACKS['CloneZero2000']]
    source,air,missing,prov = archive_inputs(path)
    require(not missing and prov['zipSha256']==jump['resources']['archiveSha256'],'unlinked air striker')
    ir = build_ir(source,air)
    commands,entry = _inputs(ir)
    sounds = set()
    body = _body(ir,prov,sounds)
    sprites = _sprites(source)
    track = _track(ir,sprites,int(body['header']['anim']))
    require(track['durations']==[3,3,9,-1] and entry['target']==body['state']==track['action'],
            'air normal activation drift')
    payload = body['controllers'][-1]['effect']
    sparks = [_track(ir,sprites,payload[key],spark=True) for key in ('sparkno','guard.sparkno')]
    resources = identity(path,prov,sounds)
    require(resources['spriteSha256']==sha256(source.sprite_source[1]).hexdigest() and
            sounds=={(2,0),(4,0),(5,0),(6,0)}, 'unlinked air sound or sprite')
    size, = [_fields(s['entries']) for s in ir['otherSections'] if s['file']==prov['dependencies']['cns']
             and s['title']=='size']
    require(size['attack.dist'].isdigit() and not any(k.startswith('attack.dist.') for k in size),
            'unproved airborne guard distances')
    target = _target(paths[PEER],engine)
    # For opposed unit-scale roots, each attack's right edge and the
    # opponent's mirrored front edge bound the inclusive contact interval.
    # A full additional unit keeps both directions disjoint at every height.
    reach = max(b[2] for frame in track['attack'] for b in frame)
    front = max(b[2] for frame in target['air']['hurt'] for b in frame)
    gap = reach+front+1
    require(0<gap<600 and gap>int(size['air.front'])+target['groundFront'] and
            all(box[2] + hurt[2] < gap for frame in track['attack'] for box in frame
                for idle in target['air']['hurt'] for hurt in idle), 'unproved air separation')
    return dict(scope='owned-vertical-air-normal-miss-v1',engine=ENGINE,jumpSha256=JUMP,resources=resources,
                commands=commands,entry=entry,body=body,air=track,target=target,sparks=sparks,
                guardDistance=int(size['attack.dist']),minimumGap=gap,attackRight=reach,targetFront=front,
                dependencyClosed=False,finalLinked=False)


def generate(archives,engine,out):
    require(not out.resolve().is_relative_to(SOURCE_ROOT) and not out.exists(),'fresh private output required')
    wire = encode(compile_air(archives,engine))
    out.parent.mkdir(parents=True,exist_ok=True)
    with out.open('xb') as stream:
        stream.write(wire)
    print('air',sha256(wire).hexdigest())


if __name__=='__main__':
    parser=ArgumentParser()
    for name in ('archives','engine','out'):
        parser.add_argument('--'+name,type=Path,required=True)
    args=parser.parse_args()
    generate(args.archives,args.engine,args.out)
