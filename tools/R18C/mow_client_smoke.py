"""Godot client (not original IKEMEN): mirrored raw keyboard input for the MOW three-state chain."""
import argparse
from pathlib import Path
import json
import re
import subprocess
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'R17'))
from r17q_acceptance import key,tokens

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--godot',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();a.out.mkdir(parents=True,exist_ok=False)
    rr=[]
    for seat in [0,1]:
        for strong in [False,True]:
            for chain in ['full','wrong','omitted']:
                state=1560 if strong else 1550;label=f'{state}-p{seat+1}-{chain}'
                back,down,front,tback=(('A','S','D','Right') if seat==0 else ('Right','Down','Left','A'))
                light,heavy=(('U','I') if seat==0 else ('Slash','Semicolon'))
                kick=(heavy if strong else light)
                wrong=(light if strong else heavy)
                def k(t,n,u=None):return key(t,n,u,True)
                cast=60
                schedule=k(10,back,48)+k(10,tback,48)+k(cast-8,back,cast-4)+k(cast-6,down,cast)+k(cast-2,front,cast+1)+k(cast,kick)
                def tap(t,b):return k(t-2,front)+k(t,front)+k(t,b)
                if chain!='omitted':
                    schedule+=tap(cast+11 if strong else cast+7, kick if chain=='full' else wrong)
                    if chain=='full':
                        dispatch=cast+(17 if strong else 10)
                        schedule+=tap(dispatch+6,kick)
                log=(a.out/(label+'.log')).resolve()
                argv=[str(a.godot.resolve()),'--headless','--path','.','--fixed-fps','60','--log-file',str(log),'--',
                      '--frozen-default-bindings','--ui-auto-start=pvp','--ui-auto-stage=wing-twin-dragon-tower',
                      '--ui-mode2','--ui-quit-frame=600','--move-audit','--sprite-frame-audit','--visual-audit','--audio-audit',*schedule]
                proc=subprocess.run(argv,timeout=40,stdout=subprocess.DEVNULL,stderr=subprocess.STDOUT)
                raw=log.read_text()
                names=[];audios={}
                for x in tokens(raw,'MoveAudit'):
                    if x.get('fighter')!=str(seat):continue
                    match=re.fullmatch(r'TerryMowCharge(\d+)',x.get('move',''))
                    if match and match[1] not in names:
                        names.append(match[1])
                for x in tokens(raw,'AudioAudit'):
                    if x.get('seat')!=str(seat):continue
                    match=re.fullmatch(r'TerryMowCharge(\d+)',x.get('move',''))
                    if match:audios[match[1]]=audios.get(match[1],0)+1
                expected=[str(state),str(state+1),'1552'] if chain=='full' else [str(state)]
                sprites=list({int(x['action']) for x in tokens(raw,'SpriteFrameAudit')
                    if x.get('fighter')==str(seat) and x.get('move','').startswith('TerryMowCharge')})
                errors=[l for l in raw.splitlines() if l.startswith(('ERROR:','SCRIPT ERROR:'))]
                ok=proc.returncode==0 and not errors and names==expected and all(audios.get(n,0)==2 for n in expected)
                row={'case':label,'ok':ok,'states':names,'expected':expected,'actorAudioCues':audios,'actions':sorted(sprites),'errors':errors[:8]}
                rr.append(row);print(row,flush=True)
    (a.out/'summary.json').write_text(json.dumps(rr,indent=2)+'\n')
    return int(not all(row['ok'] for row in rr))
if __name__=='__main__':raise SystemExit(main())
