"""Exercise RB2 pause move-list against parsed UI labels and in-process logic."""
import argparse
from pathlib import Path
import json
import subprocess
import sys
import os

sys.path.insert(0,'tools/R17')
from r17q_acceptance import key, rows

p=argparse.ArgumentParser(description=__doc__)
p.add_argument('--godot',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
a=p.parse_args()
o=a.out.resolve();o.mkdir(parents=True,exist_ok=False)
env={**os.environ,'XDG_DATA_HOME':str(o/'xdg'),'APPDATA':str(o/'profile'),'LOCALAPPDATA':str(o/'local')}
log=o/'client.log'
keys=[*key(450,'Escape'),*key(465,'Up'),*key(480,'Up'),*key(495,'Enter'),
      *key(525,'Right'),*key(555,'Right')]
for t in range(575,901,30):
    keys+=key(t,'Down')
keys+=key(915,'Right')+key(945,'Escape')+key(975,'Escape')
arg=[str(a.godot),'--headless','--path','.', '--fixed-fps','60','--log-file',str(log),'--',
     '--frozen-default-bindings','--no-preload','--ui-auto-start=training','--ui-rb2-p1','--ui-flow-audit','--ui-move-list-audit',
     '--ui-quit-frame=1030',*keys]
proc=subprocess.run(arg,env=env,timeout=90,stdout=subprocess.DEVNULL,stderr=subprocess.STDOUT)
text=log.read_text(encoding='utf-8-sig')
flow=rows(text,'FlowAudit'); lists=[q for q in flow if q['moveList']]
samples=rows(text,'MoveListAudit')
fire_rows=[]
for sample in samples:
    labels=sample['labels']
    for l in labels:
        if l['text'] not in ('弱火焰踢','强火焰踢'):continue
        values=sorted([v for v in labels if v['y']==l['y'] and v['x']>l['x']],key=lambda x:x['x'])
        row={'name':l['text'],'values':[x['text'] for x in values],
             'displaySizes':[x['size'] for x in values]}
        if row not in fire_rows:fire_rows.append(row)
summary=dict(ok=False, moveListFrames=len(lists), logicValues=sorted({q['logic'] for q in lists}),
    pages=sorted({q['moveCategory'] for q in lists}), fireRows=fire_rows,
    resumed=any(q['render']>=980 and not q['paused'] for q in flow),
    errors=[l for l in text.splitlines() if l.startswith(('ERROR:','SCRIPT ERROR:'))])
summary['ok']=proc.returncode==0 and not summary['errors'] and bool(lists) and len(summary['logicValues'])==1 and summary['logicValues'][0]>0 and (
    summary['pages']==[0,1,2,3]) and summary['resumed'] and any(r['values'][:4]==['8','8','19','5'] for r in fire_rows)
(o/'summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n')
print(summary)
raise SystemExit(int(not summary['ok']))
