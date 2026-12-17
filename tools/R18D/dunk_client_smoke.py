"""Real Godot client physical inputs, eight mirrored AIR chains and four brake controls."""
import argparse
import json
from pathlib import Path
import subprocess
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'R17'))
from r17q_acceptance import key,tokens

PARAMS={
    1400:('default',[1400,1401,1405],5),
    1410:('default',[1410,1411,1415],5),
    1450:('mode2',[1450,1451,1405],4),
    1460:('mode2',[1460,1461,1415],4),
}

def check(god,out,seat,state,case):
    mode,actions,sounds=PARAMS[state]
    case_name=f'{state}-p{seat+1}-{case}'
    if seat==0:step,down,back,target_back,punch,light,heavy='D','S','A','Right','J','U','I'
    else:step,down,back,target_back,punch,light,heavy='Left','Down','Right','A','Comma','Slash','Semicolon'
    kick=light if state in (1400,1450) else heavy
    cast=60
    def k(t,btn,end=None):return key(t,btn,end,True)
    schedule=k(10,back,48)+k(10,target_back,48)+k(cast-4,step,cast-3)+k(cast-2,down,cast+1)+k(cast,step)+k(cast,kick)
    if case in ('brake','late'):
        tick=cast+(8 if case=='brake' else 13)
        schedule+=k(tick,punch)+k(tick,light)
    log=(out/(case_name+'.log')).resolve()
    modes=['--ui-mode2'] if mode=='mode2' else ['--ui-p2-default']
    argv=[str(god.resolve()),'--headless','--path','.','--fixed-fps','60','--log-file',str(log),'--',
          '--frozen-default-bindings','--ui-auto-start=pvp','--ui-auto-stage=wing-twin-dragon-tower',
          '--ui-quit-frame=600','--move-audit','--sprite-frame-audit','--audio-audit','--bound-effect-audit',*modes,*schedule]
    proc=subprocess.run(argv,timeout=40,stdout=subprocess.DEVNULL,stderr=subprocess.STDOUT)
    raw=log.read_text()
    def dedup(iterable):return list(dict.fromkeys(iterable))
    rows=[row for row in tokens(raw,'SpriteFrameAudit') if row.get('fighter')==str(seat)
        and row.get('move','').startswith('TerryPowerDunk')]
    actual=dedup(int(row['action']) for row in rows)
    auev=[row for row in tokens(raw,'AudioAudit') if row.get('seat')==str(seat) and row.get('move','').startswith('TerryPowerDunk')]
    fx=[row for row in tokens(raw,'EffectAudit') if row.get('fighter')==str(seat) and row.get('clip')=='dunk_impact_effect']
    bound_ticks=sorted({int(row['tick']) for row in tokens(raw,'BoundEffectAudit')
                        if row.get('fighter')==str(seat) and row.get('move','').startswith('TerryPowerDunk')})
    errors=[x for x in raw.splitlines() if x.startswith(('ERROR:','SCRIPT ERROR:'))]
    expected=actions if case!='brake' else [1450,1455]
    good=proc.returncode==0 and not errors and actual==expected and len(auev)==(1 if case=='brake' else sounds) and len(fx)==int(case!='brake') and bound_ticks==([] if case=='brake' else list(range(9)))
    return {'case':case_name,'ok':good,'actions':actual,'expectedActions':expected,
            'audio':[r.get('original') for r in auev],'explods':len(fx),'boundTicks':bound_ticks,'errors':errors[:8]}

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--godot',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();a.out.mkdir(parents=True,exist_ok=False);rr=[]
    for seat in (0,1):
        for state in PARAMS:
            for case in (['whiff','brake','late'] if state==1450 else ['whiff']):
                row=check(a.godot,a.out,seat,state,case);rr.append(row);print(row,flush=True)
    (a.out/'summary.json').write_text(json.dumps(rr,indent=2)+'\n')
    return int(not all(r['ok'] for r in rr))
if __name__=='__main__':raise SystemExit(main())
