from pathlib import Path
import argparse, os, sys, subprocess,re,json
parse=argparse.ArgumentParser(description='R18-C Power Charge physical commands in the Godot headless client')
parse.add_argument('--godot',type=Path,required=True);parse.add_argument('--out',type=Path,required=True);a=parse.parse_args()
sys.path.insert(0,'tools/R17');from r17q_acceptance import key,tokens
o=a.out.resolve();o.mkdir(parents=True,exist_ok=False)
god=a.godot.resolve();rr=[]
for s in (1500,1510):
 for seat in (0,1):
  for outcome in ('hit','guard','whiff'):
   dirs,down,button=('AD','S','U' if s==1500 else 'I') if seat==0 else (('Right','Left'),'Down','Slash' if s==1500 else 'Semicolon')
   back,forward=dirs;tb='Right' if not seat else 'A';k=lambda t,n,u=None:key(t,n,u,True)
   cast=60;a=k(10,forward,22) if outcome!='whiff' else k(10,back,48)+k(10,tb,48)
   a+=k(cast-8,back,cast-4)+k(cast-6,down,cast)+k(cast-2,forward,cast+2)+k(cast,button,cast+2)
   if outcome=='guard':a+=k(cast+2,tb,cast+130)
   name=f'{s}-p{seat+1}-{outcome}';p=o/(name+'.log')
   cmd=[str(god),'--headless','--path','.', '--fixed-fps','60','--log-file',str(p),'--','--frozen-default-bindings',
        '--ui-auto-start=pvp','--ui-auto-stage=wing-twin-dragon-tower','--ui-p2-default','--ui-quit-frame=570','--move-audit','--sprite-frame-audit','--visual-audit','--audio-audit',*a]
   run=subprocess.run(cmd,timeout=45,stdout=subprocess.DEVNULL,stderr=subprocess.STDOUT); t=p.read_text()
   id=f'TerryPowerCharge{s}';actor=[e for e in tokens(t,'MoveAudit') if e.get('move')==id and str(seat)==e.get('fighter')]
   sprites=[e for e in tokens(t,'SpriteFrameAudit') if str(s)==e.get('action') and str(seat)==e.get('fighter')]
   events=[e for l in t.splitlines() if l.startswith('[VisualAudit]') for e in re.findall(r'BattleEvent [{] ([^{}]*)[}]',l) if id in e and re.search(r'Type = (Hit|Blocked),',e)]
   sounds=[e for e in tokens(t,'AudioAudit') if e.get('move')==id]
   errs=[l for l in t.splitlines() if l.startswith(('ERROR:','SCRIPT ERROR:'))]
   ok=run.returncode==0 and not errs and actor and sprites and len(events)==int(outcome!='whiff') and (not events or ('Type = '+('Hit' if outcome=='hit' else 'Blocked')+',') in events[0]) and {int(x['tick']) for x in sounds}=={0,5 if s==1500 else 8}
   row=dict(case=name,ok=bool(ok),moveRows=len(actor),lastTick=max([int(x['elapsed']) for x in actor] or [-1]),spriteRows=len(sprites),sounds=[x.get('tick') for x in sounds],events=events,errors=errs[:8]);rr.append(row);print(row,flush=True)
(o/'summary.json').write_text(json.dumps(rr,indent=2)+'\n')

raise SystemExit(int(len(rr)!=12 or not all(row['ok'] for row in rr)))
