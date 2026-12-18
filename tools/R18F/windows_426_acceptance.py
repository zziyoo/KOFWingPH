from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import argparse,json,os,re,subprocess
p=argparse.ArgumentParser()
p.add_argument('binary',type=Path);p.add_argument('output',type=Path);p.add_argument('--export',action='store_true')
p.add_argument('--vulkan',action='store_true',help='Use Vulkan for a current-source Godot run.')
a=p.parse_args()
a.output.mkdir(parents=True,exist_ok=False)
tests=[]
modes=[('default',(1500,1510),'TerryPowerCharge'),('rb2',(1600,1610),'TerryFireKick'),('mode2',(1550,1560),'TerryMowCharge')]
for mode,ids,prefix in modes:
 for seat in (0,1):
  for strong in (False,True):
   for seq in ('41236','426','26'):
    tests.append((mode,seat,strong,seq,prefix+str(ids[strong])))
def test(case):
 mode,seat,strong,seq,expected=case
 name=f'{mode}-p{seat+1}-{int(strong)}-{seq}'
 back,down,fwd,up,b,d=('A','S','D','W','U','I') if seat==0 else ('Right','Down','Left','Up','Slash','Semicolon')
 mapping={4:{back},1:{back,down},2:{down},3:{down,fwd},6:{fwd},8:{up}}
 args=[]
 def edge(time,action,key):
  args.append(f'--ui-logic-key={time}:{action}:{key}')
 prev=set();t=40
 for digit in seq.split('-')[0]:
  new=mapping[int(digit)]
  for k in sorted(prev-new):edge(t,'up',k)
  for k in sorted(new-prev):edge(t,'down',k)
  prev=new;t+=2
  if seq.endswith('-old') and digit=='4':t+=25
  # Simulate one neutral tick between the cardinal taps on a keyboard.
  if seq=='426' and digit in '42':
   for k in sorted(prev):edge(t,'up',k)
   prev=set();t+=1
 t-=1
 for k in sorted(prev):edge(t+2,'up',k)
 for k in ([b,d] if seq.endswith('-bd') else [d if strong else b]):
  edge(t,'down',k);edge(t+2,'up',k)
 log=(a.output/(name+'.log')).resolve()
 profile=log.parent/name
 settings=profile/'roaming'/'Godot'/'app_userdata'/'NewKOF'
 settings.mkdir(parents=True)
 (settings/'settings.json').write_text('{"schemaVersion":1,"language":"zh_CN"}')
 env=dict(os.environ,APPDATA=str(profile/'roaming'),LOCALAPPDATA=str(profile/'local'))
 cmd=[str(a.binary.resolve()),*(['--rendering-method','forward_plus','--rendering-driver','vulkan','--audio-driver','Dummy','--disable-vsync'] if a.export or a.vulkan else ['--headless']),*([] if a.export else ['--path','.']), '--fixed-fps','60','--log-file',str(log),'--','--frozen-default-bindings','--ui-auto-start=pvp','--ui-auto-stage=wing-twin-dragon-tower','--ui-quit-frame=420','--power=3000','--move-audit',
  *(['--ui-mode2'] if mode=='mode2' else [f'--ui-rb2-p{seat+1}'] if mode=='rb2' else ['--ui-p2-default'] if seat==1 else []),*args]
 si=subprocess.STARTUPINFO(); si.dwFlags |= subprocess.STARTF_USESHOWWINDOW; si.wShowWindow=subprocess.SW_HIDE
 proc=subprocess.run(cmd,env=env,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,timeout=45,startupinfo=si)
 raw=log.read_text(encoding='utf-8-sig') if log.exists() else ''
 payload=[dict(re.findall(r'(\w+)=([^\s]*)',line)) for line in raw.splitlines() if line.startswith('[MoveAudit] ')]
 moves=sorted({x.get('move','') for x in payload if str(x.get('fighter'))==str(seat) and x.get('move')})
 anyhalf=any(x.startswith(('TerryPowerCharge','TerryFireKick','TerryMowCharge')) for x in moves)
 positive=seq in ('41236','426','4126','4236')
 errors=re.findall(r'^(?:ERROR|SCRIPT ERROR):.*$',raw,re.M)
 return dict(name=name,ok=proc.returncode==0 and bool(payload) and (expected in moves if positive else not anyhalf) and not errors and (not (a.export or a.vulkan) or 'Vulkan ' in raw),moves=moves,exitCode=proc.returncode,errors=errors[:2])
with ThreadPoolExecutor(max_workers=1) as pool:r=list(pool.map(test,tests))
(a.output/'summary.json').write_text(json.dumps(r,indent=2))
print(sum(t['ok'] for t in r),len(r),'passed',flush=True)
for t in r:
 if not t['ok']:print(t,flush=True)
raise SystemExit(not all(t['ok'] for t in r))
