"""Project independently repeated native precontact peer bodies; private evidence."""
import sys,json,gzip,hashlib
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
PINS='c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f'
def digest(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
FIELDS=('state','time','anim','air','draw','face','typeText','physicsText','moveText','ctrl','guard','xyvvBits')
def snap(r):return {k:r[k] for k in FIELDS}
def project(root,epochs):
    result=[]
    for epoch in epochs:
        e=epoch['entry'];name=epoch['frames'][0]['native']['route'];seat=e['seat'];peer=1-seat
        selected=[]
        for f in epoch['frames']:
            selected.append(f)
            if 'receiver' in f:break
        ticks={f['native']['tick'] for f in selected};start=min(ticks)
        events={t:[] for t in ticks|{start-1}}
        with gzip.open(root/name,'rt',errors='replace') as log:
            for line in log:
                if not line.startswith('Q182 '):continue
                r=json.loads(line[5:]);t=r.get('tick')
                if t in events:events[t].append(r)
        def one(rs,k,who):
            v=[r for r in rs if r['event']==k and r.get('seat')==who]
            if len(v)!=1:raise ValueError((name,k,who,len(v)))
            return v[0]
        first=one(events[start],'command',peer)
        initial_attack=one(events[start],'command',seat)['xyvvBits'][:2]
        prior=one(events[start-1],'preCollision',seat)
        if prior['moveText']!='I':raise ValueError('unproved initial guard distance')
        frames=[]
        for f in selected:
            t=f['native']['tick'];rs=events[t];cmd=one(rs,'command',peer);pre=one(rs,'preCollision',peer);ap=one(rs,'preCollision',seat);end=one(rs,'end',peer)
            bod=[r for r in rs if r.get('seat')==peer and r['event']=='body' and r['minus']==0]
            stack=[]
            for r in bod:
                if r['state'] not in (0,10,20,120,130,131):raise ValueError(('foreign positive body',name,t,r['state']))
                sites=[v['site'] for v in rs if v.get('seat')==peer and v.get('state')==r['state'] and v['event']=='controller' and v.get('minus')==0]
                stack.append(dict(before=snap(r),sites=sites,var59=r['var'][59],var55=r['var'][55],var10=r['var'][10],var57=r['var'][57],roundState=r['roundState']))
            # Only the physical command buffer and negative scheduler bank enter the model.
            if not bod:raise ValueError('missing peer body')
            if any(x['var59'] not in (-1,0) for x in stack):raise ValueError('non-human peer')
            if f['geometry'] is not None:
                g=f['geometry'];assert g['peerAnim']==pre['anim'] and g['peerDraw']==pre['draw'] and g['peerFace']==pre['face'] and g['peerPos']==pre['xyvvBits'][:2] and g['attackPos']==ap['xyvvBits'][:2]
            # External precontact settlement fields (never pose/reaction/collision outcome).
            economy=dict(attackerId=ap['id'],receiverId=pre['id'],attackerLife=ap['life'],receiverLife=pre['life'],attackerPower=ap['power'],receiverPower=pre['power'],attackerMax=ap['contactPowerMax'],receiverMax=pre['contactPowerMax'],mulBits=ap['contactMulBits'],attackBase=ap['contactBase'],defense=pre['defense'],kill=ap['contactKill'],guardKill=ap['contactGuardKill'],autoGuard=pre['contactAutoGuard'],unguardable=ap['contactUnguardable'])
            frames.append(dict(tick=t,raw=cmd['current'],command=snap(cmd),bodies=stack,peer=snap(pre),attack=snap(ap),economy=economy,contact='receiver' in f,end=None if 'receiver' in f else snap(end)))
        if initial_attack!=frames[0]['attack']['xyvvBits'][:2]:raise ValueError('moving first attack body outside approach authority')
        result.append(dict(route=name,seat=seat,start=start,initial=snap(first),initialAttack=initial_attack,frames=frames))
    return result
if __name__=='__main__':
    r1,r2,src,out=map(Path,sys.argv[1:]);b=src.read_bytes()
    if digest(b)!=PINS:raise ValueError('unreviewed exchange evidence')
    e=json.loads(b)['epochs'];a=project(r1,e);d=project(r2,e)
    if a!=d:raise ValueError('Independent native precontact projections diverge')
    if out.exists() or out.resolve().is_relative_to(ROOT):raise ValueError('Private deterministic output required')
    v=wire(dict(format=1,exchangePin=PINS,rounds=2,cases=a));out.write_bytes(v);out.chmod(0o600);print(digest(v),len(a),sum(len(x['frames']) for x in a),sum(len(f['bodies']) for x in a for f in x['frames']))
