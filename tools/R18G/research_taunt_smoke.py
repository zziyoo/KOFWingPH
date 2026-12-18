"""Check START in the legacy research HUD, on current source or an export."""
import argparse,json,os,re,subprocess
from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--binary',type=Path,required=True);p.add_argument('--output',type=Path,required=True)
    p.add_argument('--export',action='store_true');a=p.parse_args()
    out=a.output.resolve();out.mkdir(parents=True,exist_ok=False)
    fighter=json.loads((ROOT/'data/characters/terry98-mvp-d-mode1/mode1.fighter.json').read_text(encoding='utf-8-sig'))
    fighter['fighterId']='R18GResearchTaunt'
    config=out/'fighter.json';config.write_text(json.dumps(fighter),encoding='utf-8')
    result=[]
    for seat in (0,1):
        folder=out/f'p{seat+1}';folder.mkdir();log=folder/'game.log'
        settings=folder/'roaming/Godot/app_userdata/NewKOF';settings.mkdir(parents=True)
        (settings/'settings.json').write_text('{"schemaVersion":1,"language":"zh_CN"}',encoding='utf-8')
        env={**os.environ,'APPDATA':str(folder/'roaming'),'LOCALAPPDATA':str(folder/'local')}
        key='T' if seat==0 else 'Y'
        keys=['1:down:Key1','5:down:J','7:down:Comma','9:down:Enter','11:up:J','11:up:Comma','11:up:Enter',f'28:down:{key}',f'30:up:{key}']
        cmd=[str(a.binary.resolve()),*([] if a.export else ['--path',str(ROOT)]),'--rendering-method','forward_plus',
            '--rendering-driver','vulkan','--audio-driver','Dummy','--disable-vsync','--fixed-fps','60','--log-file',str(log),'--',
            '--frozen-default-bindings','--capture-input-only','--move-audit','--duel=120',
            f'--p1-fighter-file={config}',f'--p2-fighter-file={config}',f'--shot={folder/"end.png"}','--shotframes=118',
            *['--renderkey='+k for k in keys]]
        info=subprocess.STARTUPINFO();info.dwFlags|=subprocess.STARTF_USESHOWWINDOW;info.wShowWindow=subprocess.SW_HIDE
        with (folder/'console.log').open('w',encoding='utf-8') as console:
            proc=subprocess.run(cmd,cwd=ROOT,env=env,stdout=console,stderr=subprocess.STDOUT,timeout=60,startupinfo=info)
        text=log.read_text(encoding='utf-8-sig')
        rows=[dict(re.findall(r'(\w+)=([^\s]*)',line)) for line in text.splitlines() if line.startswith('[MoveAudit] ')]
        active=[r for r in rows if r.get('fighter')==str(seat) and r.get('move')=='TerryTaunt160']
        errors=[line for line in text.splitlines() if line.startswith(('ERROR:','SCRIPT ERROR:'))]
        ok=proc.returncode==0 and not errors and 'Vulkan ' in text and [int(r['elapsed']) for r in active]==list(range(53))
        result.append({'seat':seat,'ok':ok,'moveFrames':len(active),'errors':errors})
    (out/'summary.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
    print(sum(r['ok'] for r in result),'/',len(result),'passed')
    return 0 if all(r['ok'] for r in result) else 1


if __name__=='__main__':raise SystemExit(main())
