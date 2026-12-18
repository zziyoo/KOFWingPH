"""Compare deterministic states, decisions and action events via real shipped EXE entry points."""
import argparse, hashlib, json, os, re, subprocess, sys, platform
from pathlib import Path

def key(t,n,u=None,kind='logic'):
    prefix='--ui-logic-key' if kind=='logic' else '--ui-key'
    return [f'{prefix}={t}:down:{n}',f'{prefix}={u if u is not None else t+1}:up:{n}']
def scenarios():
    # Isolated counterpart to OFF/WALL performance; no frame audit flags in timed matrix.
    charge=key(10,'D',22)+key(52,'A',56)+key(54,'S',60)+key(58,'D',62)+key(60,'U',62)
    return {
      'pvp-opening-input':('pvp',key(245,'D',285,'render')+key(258,'J',260,'render'),['TerryStandLightPunch']),
      'pvp-charge':('pvp',['--ui-p2-default',*charge],['TerryPowerCharge1500']),
      'mode2-dunk-brake':('pvp',['--ui-mode2',*key(10,'A',48),*key(10,'Right',48),*key(56,'D',57),*key(58,'S',61),*key(60,'D'),*key(60,'U'),*key(68,'J'),*key(68,'U')],['TerryPowerDunk']),
      'training':('training',key(95,'J')+key(150,'U'),['TerryStand']),
      'cpu':('cpu',key(95,'D',140)+key(141,'J'),['Terry']),
      'team':('team',key(95,'D',140)+key(141,'J'),['Terry']),
    }
def capture(exe,folder,case,mode,extra):
    folder.mkdir(parents=True,exist_ok=False); prof=folder/'profile'
    env=dict(os.environ);start=None
    if os.name=='nt':
        env.update(APPDATA=str(prof/'r'),LOCALAPPDATA=str(prof/'l')); dst=prof/'r'/'Godot'/'app_userdata'/'NewKOF'
        # Keep a normal visible window, as in the original R17 release protocol.
    else:
        env.update(HOME=str(prof),XDG_CONFIG_HOME=str(prof/'config'),XDG_CACHE_HOME=str(prof/'cache'),XDG_DATA_HOME=str(prof/'data'));dst=prof/'data'/'godot'/'app_userdata'/'NewKOF'
    dst.mkdir(parents=True); (dst/'settings.json').write_text('{"schemaVersion":1,"language":"zh_CN"}')
    engine=['--rendering-method','forward_plus','--rendering-driver','vulkan'] if os.name=='nt' else ['--headless']
    log=folder/'client.log'
    cmd=[str(exe),*engine,'--fixed-fps','60','--audio-driver','Dummy','--log-file',str(log),'--',*(['--ui-auto-stage=wing-twin-dragon-tower'] if mode!='training' else []),'--frozen-default-bindings',f'--ui-auto-start={mode}','--ui-quit-frame=660','--visual-audit','--move-audit','--sprite-frame-audit','--audio-audit',*extra]
    with (folder/'console.log').open('wb') as f:subprocess.run(cmd,env=env,cwd=exe.parent,stdout=f,stderr=subprocess.STDOUT,check=True,timeout=90,startupinfo=start)
    txt=log.read_text(encoding='utf-8-sig',errors='replace')
    if '[MvpScreen] Battle' not in txt or re.search(r'^(ERROR:|SCRIPT ERROR:)',txt,flags=re.M):raise ValueError(case+': no real match or errors logged')
    ts=[s for s in txt.splitlines() if s.startswith(('[VisualAudit]','[MoveAudit]','[SpriteFrameAudit]','[AudioAudit]','[OpeningInput]'))]
    if len(ts)<250:raise ValueError(f'{case}: not enough comparable authoritative/audit observations')
    return ts
def compare_cases(base,cand,out):
    rows=[]
    for k,(mode,seq,expected) in scenarios().items():
        try:
            a,b=(capture(e,out/(k+'-'+v),k,mode,seq) for e,v in ((base,'base'),(cand,'candidate')))
            if not all(any(t in l for l in a) for t in expected):raise ValueError('expected move not produced: '+str(expected))
            if a!=b:raise ValueError('state/sequence mismatch near row '+str(next((i for i,(x,y)in enumerate(zip(a,b)) if x!=y),min(map(len,[a,b])))))
            row={'case':k,'ok':True,'rows':len(a),'visualRows':sum(v.startswith('[VisualAudit]') for v in a),'hash':hashlib.sha256(('\n'.join(a)+'\n').encode()).hexdigest(),'expected':expected}
        except (ValueError,OSError,subprocess.SubprocessError) as ex:row={'case':k,'ok':False,'error':str(ex)}
        rows.append(row);(out/'behavior.json').write_text(json.dumps(rows,indent=2));print(row,flush=True)
    return int(not all(r['ok'] for r in rows))
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--base',required=True,type=Path);p.add_argument('--candidate',required=True,type=Path);p.add_argument('--out',required=True,type=Path);a=p.parse_args()
    b,c=a.base.resolve(strict=True),a.candidate.resolve(strict=True); d=a.out.resolve()
    if b.parent==c.parent or any(v.parent.name.lower() in ('windows','windows-rollback') for v in (b,c)) or d.exists():p.error('use only independent temporary package copies and a fresh output directory')
    d.mkdir(parents=True);raise SystemExit(compare_cases(b,c,d))
