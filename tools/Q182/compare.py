"""Compare independent private runs in order, with no trace input to the simulator."""
from collections import defaultdict
import gzip
import hashlib
import json
import os
from pathlib import Path
import sys

from collect import ACTIONS, KEYS, PACKS, PIN, ROUTES, TERRY, checksum, require


def normalized(path):
    raw = gzip.decompress(path.read_bytes()).splitlines()
    require(b'PASS' in raw and sum(x.startswith(b'BIRTH ') for x in raw) == 2, 'native run incomplete')
    return b''.join(x+b'\n' for x in raw if x.startswith((b'BIRTH ', b'Q182 ')))


def one(items):
    value, = items
    return value


def chain(rows, fields):
    out = []
    for r in rows:
        data = [r[k] for k in fields.split()]
        if not out or out[-1][1:] != data:
            out.append([r['tick'], *data])
    return out


def note(raw, seat, route, source):
    events = defaultdict(list)
    rng = None
    draws = seq = 0
    for line in raw.splitlines():
        if not line.startswith(b'Q182 '):
            continue
        r = json.loads(line[5:])
        event = r['event']
        seq += 1
        require(r['seq'] == seq, 'missing or repeated native row')
        if event == 'input' and r['tick'] == 0:
            rng = r['rng']
        if event == 'random':
            require(r['before'] == rng and r['after'] == rng*16807 % 2147483647, 'RNG discontinuity')
            rng = r['after']
            draws += 1
        require(r['draws'] == draws and (rng is None or rng == r['rng']), 'unaccounted draw')
        events[event].append(r)

    ready = one(events['ready'])
    start = ready['tick']
    require((ready['subject'],ready['route']) == (seat,route), 'wrong route')
    require([r['tick'] for r in events['input']] == list(range(start+280)), 'input coverage')
    require(all(r['keys'] == [0,0] for r in events['input'][:start]), 'early inputs')

    def by(event, side=seat):
        return [r for r in events[event] if r.get('seat') == side]

    def frames(event, side):
        data = by(event,side)
        require([r['tick'] for r in data] == list(range(0 if event=='end' else start, start+280)),
                'partial phase '+event)
        return {r['tick']:r for r in data}

    a,d = frames('end',seat),frames('end',1-seat)
    phases = ('command','prepared','action','finish','preCollision','postCollision','end')
    for side in (0,1):
        order = [frames(tag,side) for tag in phases]
        for t in range(start,start+280):
            pos = [frame[t]['seq'] for frame in order]
            require(sorted(pos) == pos and events['input'][t]['seq'] < pos[0], 'phase order')
            b = order[0][t]
            keys = events['input'][t]['keys'][0 if side==seat else 1]
            require((b['current'][0]>0) == bool(keys&2), 'down level')
            if t>start:
                require(b['previous'] == order[0][t-1]['current'], 'input edge')
    require(all(x[start-1]['ctrl'] and x[start-1]['state']==0 for x in (a,d)), 'no ready handoff')
    require(all(by('definition',side) for side in (0,1)), 'no compiled definitions')
    if source['character']=='Terry98':
        for side in (0,1):
            for n in (10,11,12,*ACTIONS):
                rec=one(x for x in by('definition',side) if x['state']==n)
                require(rec['owner']==side and any(x['no']==n and rec['file'].lower().endswith(
                    '/'+x['file'].lower()) for x in source['states']), 'compiled owner drift')
                if n<100:
                    require(Path(rec['file']).name.lower()=='common_kof.cns', 'public body substituted')
    require(all(r['air'] - r['total'] == r['animTime'] for r in by('end') if 'air' in r),
            'animation trigger time drift')
    rows = list(a.values())[start:]
    peer = list(d.values())[start:]
    issue = start+58
    btn = route[0] if route[0] in KEYS else None
    if btn:
        mask = dict(x=128,y=256,a=16,b=32)[btn]
        require(events['input'][issue]['keys'][0] == 2|mask and
                sum(bool(r['keys'][0]&mask) for r in events['input']) == 1, 'attack edge')
    bodies = by('body')
    defs = by('hitdef')
    hitcalls = [r for r in by('controller') if r['kind']=='main.hitDef']
    require(len(hitcalls) == len(defs), 'HitDef issue count')
    schema = []
    for h in defs:
        prev = max((r for r in hitcalls if r['seq'] < h['seq']), key=lambda r:r['seq'])
        stages = [r for x in ('resetHD','attrHD','parsedHD') for r in by(x)
                  if prev['seq'] < r['seq'] < h['seq']]
        require([r['event'] for r in stages] in (['resetHD','attrHD','parsedHD'], ['resetHD','parsedHD'])
                and all(r['site']==h['site'] and r['tick']==h['tick'] for r in [prev,*stages]),
                'controller/HitDef identity or ordering')
        if h['state'] in ACTIONS:
            require(any(x['no']==h['state'] and any(c['kind']=='hitdef' and c['site']==h['site']
                    for c in x['controllers']) for x in source['states']), 'source site drift')
        schema.append(dict(dispatch=prev, phases=stages, final=h))
    results = [r for r in by('overlap') if r['result'] != 0]
    active = [r for r in by('preCollision') if r['clsn1']]
    selected = [r for r in bodies if r['tick']>=issue and r['state'] in ACTIONS]
    n = selected[0]['state'] if selected else None
    returned = next((r['tick'] for r in rows if selected and selected[-1]['tick'] <= r['tick'] < start+178
                     and r['state']==11 and r['ctrl']),None)
    turn = next((r for r in rows if r['state']==11 and r['anim']==6 and r['face']!=rows[0]['face']),None)
    endturn = next((r['tick'] for r in rows if turn and r['tick']>turn['tick'] and
                    r['state']==11 and r['anim']==11),None)
    loop = next((r for r in rows if r['state']==11 and r['anim']==11 and r['total']>0 and r['animTime']==0),None)
    at11 = 'state prev time anim air animTime total cur elemTime draw loopCount loopEnd ctrl'
    span = [] if not loop else chain([a[t] for t in range(loop['tick']-1,min(loop['tick']+3,start+280))],at11)
    sites = [dict(tick=r['tick'], state=r['state'], time=r['time'], site=r['site'],
                  kind=r['kind'], v12=r['v12'], ctrl=r['ctrl'], anim=r['anim'])
             for r in by('controller') if r['minus']==0 and r['state'] in ACTIONS]
    return dict(seat=seat,route=route,ready=start,steps=len(a),rows=seq,draws=draws,finalSeed=rng,
                definitions=by('definition'),states=chain(rows,'state prev anim ctrl type move physics face'),
                peer=chain(peer,'state prev anim ctrl type move physics face'),
                controlledEnd=all(x[-1]['state']==0 and x[-1]['ctrl'] for x in (rows,peer)),
                firstTurn6=turn and turn['tick'],returnFromTurn=endturn,finite11Boundary=span,
                sites=sites, activeTicks=[[r[k] for k in ('tick','state','attr','atktmp','hitonce','v12')]
                                         for r in active], selected=n,returned11=returned,
                issueGap=abs(a[issue-1]['x']-d[issue-1]['x']),v12=chain(bodies,'v12'),
                hitdefs=schema,results=results,fallTicks=[r['tick'] for r in peer if r['fall']],
                lifeMeter=chain(rows,'life power'),peerLifeMeter=chain(peer,'life power'),
                paidToPeer=d[issue-1]['life']-peer[-1]['life'],
                activeV12=sorted({r['v12'] for r in active if r['state'] in ACTIONS}),
                fired3=[r['tick'] for r in defs if r['state'] in ACTIONS and r['site']==3])



def coverage(routes, targets):
    gaps = []
    for seat in (0,1):
        side = [r for r in routes if r['seat']==seat]
        hold = one(r for r in side if r['route']=='hold')
        path = [r[1] for i, r in enumerate(hold['states'])
                if i == 0 or r[1] != hold['states'][i-1][1]]
        if path != [0,10,11,12,0] or not hold['controlledEnd']:
            gaps.append([seat,'held crouch path'])
        boundary = hold['finite11Boundary']
        if len(boundary)<3 or boundary[2][1:2] != [11]:
            gaps.append([seat,'finite 11 end'])
        if not any(r['returnFromTurn'] for r in side):
            gaps.append([seat,'turn 6 to 11'])
        for n in targets:
            for label in ('near','far'):
                candidates = [r for r in side if r['route'].endswith('-'+label) and r['selected']==n]
                if len(candidates)!=1:
                    gaps.append([seat,n,label,'selection'])
                    continue
                r = candidates[0]
                hits = [v['result'] for v in r['results'] if v['state']==n]
                if not (any(a[1]==n for a in r['activeTicks']) and
                        any(h['final']['state']==n for h in r['hitdefs']) and
                        r['returned11'] and r['controlledEnd']):
                    gaps.append([seat,n,label,'attack/return'])
                if label=='near' and (1 not in hits or r['paidToPeer']<=0):
                    gaps.append([seat,n,label,'no paid contact'])
                if label=='far' and (r['results'] or r['paidToPeer']!=0):
                    gaps.append([seat,n,label,'no verified whiff'])
    return gaps


def compare(out):
    os.umask(0o077)
    src = json.loads((out/'source.json').read_bytes())
    name = src['character']
    expected = PACKS[name]
    require(name in ('Terry98','CloneZero2000') and src['provenance']['zipSha256']==expected
            and src['engine']==PIN and src['version']==1, 'inventory drift')
    for f in ('collect.py','observe.go.in'):
        require(src['tools'][f] == checksum(Path(__file__).with_name(f)), 'capture revision mismatch')
    digest = hashlib.sha256()
    manifest, rows = {}, []
    for route in ROUTES:
        for seat in (0,1):
            key = f'{seat}-{route}.log.gz'
            paths = [out/run/key for run in ('run1','run2')]
            a,b = map(normalized, paths)
            require(a==b, 'independent native observations differ '+key)
            digest.update(key.encode()+b'\n'+a)
            manifest[key] = dict(raw=[checksum(p) for p in paths], observed=hashlib.sha256(a).hexdigest())
            rows.append(note(a, seat, route, src))
    is_terry = expected==TERRY
    gaps = coverage(rows, ACTIONS if is_terry else (400,410,430))
    observed = set()
    for r in rows:
        if not r['route'].endswith('-near') or r['paidToPeer']<=0:
            continue
        for v in r['results']:
            if v['result']!=1 or v['state']!=r['selected']:
                continue
            emitted = [h['final'] for h in r['hitdefs'] if h['final']['state']==v['state']
                       and h['final']['seq'] < v['seq']]
            require(emitted, 'no finalized HitDef before hit')
            ground = emitted[-1]['ground']
            observed.add(ground)
            if ground==3 and not r['fallTicks']:
                gaps.append([r['seat'],r['route'],'trip without fall'])
    if not {2,3}.issubset(observed):
        gaps.append(['low and trip not both observed'])
    fires = sum(len(r['fired3']) for r in rows)
    result = dict(character=name, archive=expected, engine=PIN, inventory=checksum(out/'source.json'),
                  rounds=2, cases=len(rows), stepsPerRun=sum(r['steps'] for r in rows),
                  rngPerRun=sum(r['draws'] for r in rows), recordsPerRun=sum(r['rows'] for r in rows),
                  digest=digest.hexdigest(), groundTypes=sorted(observed), site3Calls=fires,
                  site3Scope='inspect per-site observations' if fires else 'unobserved, reject',
                  v12Active=sorted({v for r in rows for v in r['activeV12']}),
                  gaps=gaps, terrySteps=sum(r['steps'] for r in rows) if is_terry else 0)
    for file, data in [('matrix',rows), ('manifest',manifest), ('receipt',result)]:
        (out/(file+'.json')).write_text(json.dumps(data, ensure_ascii=True, sort_keys=True, indent=2)+'\n')
    print(json.dumps(result,sort_keys=True))
    require(not gaps,'coverage incomplete, retain private evidence')


if __name__=='__main__':
    compare(Path(sys.argv[1]).resolve())
