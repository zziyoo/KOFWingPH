"""Cloud/Linux client evidence from real selection/menu and physical input."""
from pathlib import Path
import argparse
from concurrent.futures import ThreadPoolExecutor
import json
import os
import re
import subprocess
import sys

sys.path.insert(0,'tools/R17')
from r17q_acceptance import key,tokens

def cases():
    for seat in (0,1):
        for label,seq,button,move in [
            ('fire-b',(4,1,2,3,6),'B','TerryFireKick1600'),
            ('fire-d',(4,1,2,3,6),'D','TerryFireKick1610'),
            ('kong-a',(6,2,3),'A','TerryDoubleKong1700'),
            ('kong-c',(6,2,3),'C','TerryDoubleKong1700'),
            ('charge-a',(2,8),'A','TerryRisingTackle1200'),
            ('charge-c',(2,8),'C','TerryRisingTackle1210'),
            ('dunk-b',(2,3,6,2,3,6),'B','TerryDunkGeyser3300'),
            ('dunk-max',(2,3,6,2,3,6),'BD','TerryMaxDunkGeyser3350'),
            ('start',(),'T','TerryTaunt160'),
        ]:
            yield seat,label,seq,button,move,'pvp'
    yield 0,'practice',(4,1,2,3,6),'B','TerryFireKick1600','training'

def test(case,god,out):
    seat,label,seq,button,move,mode=case
    up,down,back,forward= ('W','S','A','D') if seat==0 else ('Up','Down','Right','Left')
    bybutton=dict(zip('ABCDT',('J','U','K','I','T') if seat==0 else
                  ('Comma','Slash','Period','Semicolon','Y'),strict=True))
    directions={4:[back],1:[back,down],2:[down],3:[down,forward],6:[forward],8:[up]}
    logical=40
    args=[]
    if label.startswith('dunk'):
        # Managed arena starts at its authored ±70, not research --duel. Both
        # players give ground before the motion so the apex does not jump past
        # a stationary opponent before its late forward dive box reaches them.
        args.extend(key(16,'A',36,True))
        args.extend(key(16,'Right',36,True))
    if label.startswith('charge'):
        args.extend(key(logical,down,logical+33,True));logical+=33
        args.extend(key(logical,up,logical+2,True))
    else:
        prev=set()
        for d in seq:
            new=set(directions[d])
            for k in sorted(prev-new):args.append(f'--ui-logic-key={logical}:up:{k}')
            for k in sorted(new-prev):args.append(f'--ui-logic-key={logical}:down:{k}')
            prev=new
            logical+=2
        # Native Godot keyboard bridge gets at least one held direction with the attack.
        logical-=int(bool(seq))
        for k in sorted(prev):args.append(f'--ui-logic-key={logical+2}:up:{k}')
    for each in button:args.extend(key(logical,bybutton[each],logical+2,True))
    name=f'{mode}-P{seat+1}-{label}'
    path=out/(name+'.log')
    env=os.environ.copy()
    # Separate user data, existing player settings are not read or written.
    env['XDG_DATA_HOME']=str(out/'xdg'/name)
    cmd=[str(god),'--headless','--path','.', '--fixed-fps','60','--log-file',str(path),'--',
         '--frozen-default-bindings',f'--ui-auto-start={mode}',
         *(['--ui-auto-stage=wing-twin-dragon-tower'] if mode!='training' else []),
         f'--ui-rb2-p{seat+1}','--ui-quit-frame=540','--power=3000','--move-audit',
         *(['--projectile-contact-audit'] if label.startswith('dunk') else []),
         '--sprite-frame-audit','--visual-audit','--audio-audit',*args]
    try:
        proc=subprocess.run(cmd,timeout=60,env=env,stdout=subprocess.DEVNULL,stderr=subprocess.STDOUT)
        code=proc.returncode
    except subprocess.TimeoutExpired:
        code=-1
    text=path.read_text(encoding='utf-8-sig') if path.is_file() else ''
    actor=[x for x in tokens(text,'MoveAudit') if x.get('id')=='TerryStrongRisingTackleMode1' and x.get('fighter')==str(seat)]
    frames=[x for x in actor if x.get('move')==move]
    sounds=[x for x in tokens(text,'AudioAudit') if x.get('move')==move]
    sprites=[x for x in tokens(text,'SpriteFrameAudit') if x.get('fighter')==str(seat) and x.get('move')==move]
    errors=[l for l in text.splitlines() if l.startswith(('ERROR:','SCRIPT ERROR:'))]
    land=[x for x in actor if x.get('move')==move+'Landing']
    bound=[x for x in tokens(text,'MoveAudit') if x.get('fighter')==str(1-seat) and x.get('state')=='Thrown']
    ok=code==0 and bool(frames) and not errors and bool(sprites) and bool(sounds)
    waves={x['id'] for x in tokens(text,'ProjectileRenderAudit') if x.get('owner')==str(seat)
        and x.get('clip','').startswith('projectile_'+move+'Wave') and x.get('action')=='3021'}
    if label.startswith('dunk'):
        ok=ok and bool(land) and bool(bound) and len(waves)==(5 if label.endswith('max') else 1)
    return dict(name=name,ok=ok,frames=len(frames),samples=sprites[:1],soundCues=len(sounds),error=errors[:6],
                 actorId=actor[0].get('id') if actor else None,inputFrames=logical,bindFrames=len(bound),landingFrames=len(land),waves=len(waves))

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--godot',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    p.add_argument('--only')
    a=p.parse_args()
    out=a.out.resolve();out.mkdir(parents=True,exist_ok=False)
    selected=[c for c in cases() if a.only is None or a.only in c[1]]
    with ThreadPoolExecutor(max_workers=2) as pool:
        report=list(pool.map(lambda case:test(case,a.godot.resolve(),out),selected))
    for row in report:print(row,flush=True)
    (out/'summary.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n')
    raise SystemExit(int(not report or not all(row['ok'] for row in report)))
