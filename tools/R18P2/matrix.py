"""Four-arm Windows Vulkan cold/warm matrix. Raw callbacks are never called presents."""
import argparse
import csv
import hashlib
import json
import math
import os
from pathlib import Path
import re
import shutil
import subprocess
import time

from prepare_r2r import read_pe, target_version
from trace_analyse import parse, report


def sha(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream,'sha256').hexdigest()


def inventory(root):
    return {p.relative_to(root).as_posix():sha(p) for p in sorted(root.rglob('*')) if p.is_file()}


def save(path,value):
    path.write_text(json.dumps(value,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')


def replace(source,dest):
    temporary=dest.with_name(dest.name+'.replacement')
    shutil.copyfile(source,temporary)
    temporary.replace(dest)  # never truncate the shared original inode


def prepare(args):
    out=args.output.resolve();out.mkdir(parents=True,exist_ok=False)
    source=args.package.resolve();rt=source/'data_NewKOF_windows_x86_64'
    platform,version=target_version(json.loads((rt/'NewKOF.deps.json').read_text(encoding='utf-8-sig')))
    compiler=subprocess.check_output([str(args.crossgen2.resolve()),'--version'],text=True).strip()
    if os.name!='nt' or platform!='windows' or compiler.split('+')[0]!=version:
        raise ValueError('native Windows compiler and exact runtime version required')
    files=[p for p in source.rglob('*') if p.is_file() and (p.suffix in ('.exe','.pck') or rt in p.parents)]
    builds={}
    for arm in ('baseline','compact','r2r','compact-r2r'):
        root=out/arm;root.mkdir()
        for p in files:
            dest=root/p.relative_to(source);dest.parent.mkdir(parents=True,exist_ok=True);os.link(p,dest)
        assembly=args.compact if arm.startswith('compact') else args.baseline
        replace(assembly,root/rt.name/'NewKOF.dll')
        replace(args.core,root/rt.name/'NewKOF.BattleCore.dll')
        if 'r2r' in arm:
            work=out/'compiler'/arm;work.mkdir(parents=True)
            target=root/rt.name
            refs=[p for p in target.glob('*.dll') if read_pe(p) is not None]
            for name in ('NewKOF.dll','NewKOF.BattleCore.dll'):
                rsp=work/(name+'.rsp');native=work/name
                rsp.write_text('\n'.join(['--targetos','windows','--targetarch','x64','-O','--parallelism','2',
                    *[f'-r:"{p}"' for p in refs],f'-o:"{native}"',f'"{target/name}"'])+'\n',encoding='utf-8')
                with (work/(name+'.log')).open('wb') as log:
                    subprocess.run([str(args.crossgen2.resolve()),'@'+str(rsp)],stdout=log,stderr=subprocess.STDOUT,check=True,timeout=300)
                if not read_pe(native)['r2r']:raise ValueError('missing ReadyToRun header')
                replace(native,target/name)
        builds[arm]={'files':inventory(root),'r2r':{n:read_pe(root/rt.name/n) for n in ('NewKOF.dll','NewKOF.BattleCore.dll')}}
    save(out/'builds.json',{'runtime':version,'compiler':compiler,'arms':builds,
         'sharedPck':sha(source/'NewKOF.pck'),'sourceAssemblies':{str(p):sha(p) for p in (args.baseline,args.compact,args.core)},
         'note':'Identical RB2+426 gameplay/configuration; compact only changes presentation manifest storage. No game settings modified.'})


def fps(log):
    values=[];pending=None;backlog=[];entry=0
    for line in log.splitlines():
        if line=='[MvpScreen] Battle':entry+=1
        match=re.fullmatch(r'Project FPS: (\d+)',line)
        if match:
            if pending is not None:raise ValueError('FPS sample overwritten before its phase record')
            pending=int(match[1])
        match=re.match(r'\[MvpRealtime\] backlog=(\d+) phase=(True|False) logic=(-?\d+)',line)
        if match:
            if pending is None:raise ValueError('unpaired FPS sample')
            backlog.append(int(match[1]));phase='opening' if match[2]=='True' and match[3]=='0' else 'active' if match[2]=='False' and int(match[3])>0 else 'other'
            values.append({'phase':phase,'fps':pending,'entry':entry,'coldProcessEntry':entry==1});pending=None
    if not values or pending is not None:raise ValueError('missing/incomplete FPS sequence')
    import statistics
    def phases(rows):
        return {phase:{'min':min(v),'median':statistics.median(v),'samples':len(v)}
                for phase in ('opening','active','other') if (v:=[r['fps'] for r in rows if r['phase']==phase])}
    return {'raw':values,'maxBacklog':max(backlog),'phases':phases(values),
            'perEntry':{str(e):phases([r for r in values if r['entry']==e]) for e in sorted({r['entry'] for r in values})}}


def run(args):
    builds=args.builds.resolve();meta=json.loads((builds/'builds.json').read_text(encoding='utf-8'))
    out=args.output.resolve();out.mkdir(parents=True,exist_ok=False)
    real=Path(os.environ['APPDATA'])/'Godot/app_userdata/NewKOF'
    protected={p:sha(real/p) for p in ('settings.json','input_bindings.json') if (real/p).is_file()}
    settings=(real/'settings.json').read_bytes() if (real/'settings.json').is_file() else b'{"schemaVersion":1,"language":"zh_CN"}'
    bindings=(real/'input_bindings.json').read_bytes() if (real/'input_bindings.json').is_file() else None
    results=[]
    for round_ in range(3):
        arms=list(meta['arms']);arms=arms[round_:]+arms[:round_]
        for mode in (('pvp','training') if round_%2==0 else ('training','pvp')):
            for probe in (('off','main') if round_%2==0 else ('main','off')):
                for arm in arms:
                    leaf=out/f'r{round_+1}-{mode}-{probe}-{arm}';leaf.mkdir()
                    profile=leaf/'profile';user=profile/'r/Godot/app_userdata/NewKOF';user.mkdir(parents=True)
                    (user/'settings.json').write_bytes(settings)
                    if bindings:(user/'input_bindings.json').write_bytes(bindings)
                    env={**os.environ,'APPDATA':str(profile/'r'),'LOCALAPPDATA':str(profile/'l')}
                    exe=builds/arm/'NewKOF.exe';log=leaf/'game.log';trace=leaf/'trace.tsv'
                    cmd=[str(exe),'--rendering-method','forward_plus','--rendering-driver','vulkan',
                         '--disable-vsync','--max-fps','60','--log-file',str(log),'--','--ui-maxfps=60','--ui-fps-audit',f'--ui-auto-start={mode}']
                    cmd+=['--ui-auto-stage=wing-cathedral','--ui-quit-frame=1500'] if mode=='pvp' else ['--ui-training-cycles=2','--ui-quit-frame=2300']
                    if probe!='off':cmd += ['--nk-stage-trace='+str(trace),'--nk-stage-trace-level=main']
                    row={'round':round_+1,'mode':mode,'probe':probe,'arm':arm,'command':cmd,'ok':False}
                    start=time.monotonic()
                    try:
                        with (leaf/'console.log').open('wb') as console:
                            proc=subprocess.run(cmd,cwd=exe.parent,env=env,stdout=console,stderr=subprocess.STDOUT,timeout=140)
                        raw=log.read_text(encoding='utf-8-sig',errors='replace')
                        row.update(exitCode=proc.returncode,seconds=time.monotonic()-start,logSha256=sha(log),fps=fps(raw))
                        errors=re.findall(r'^(?:ERROR|SCRIPT ERROR|USER ERROR):.*$',raw,re.M)
                        row['errors']=errors
                        if proc.returncode or errors:raise ValueError('client exit/errors: '+str(errors[:2]))
                        if not re.search(r'^Vulkan .*Forward\+.*NVIDIA',raw,re.M):raise ValueError('missing NVIDIA Vulkan Forward+')
                        if raw.count('[MvpScreen] Battle')!=(1 if mode=='pvp' else 3):raise ValueError('wrong entry count')
                        if mode=='training' and '[MvpCycle] done cycles=2 failures=0' not in raw:raise ValueError('re-entry incomplete')
                        if (probe!='off')!=trace.exists():raise ValueError('instrumentation enable/disable mismatch')
                        if trace.exists():
                            parsed=parse(trace.read_text(encoding='utf-8-sig'))
                            row['callbackMetrics']=report(parsed)
                            if not parsed['qpc_verified']:raise ValueError('QPC calibration failed')
                        phases=row['fps']['phases']
                        row['fpsGate']=all(p in phases for p in ('opening','active')) and phases['opening']['min']>=50 and phases['active']['min']>=59 and phases['active']['median']==60 and row['fps']['maxBacklog']==0
                        row['ok']=True
                    except (OSError,ValueError,subprocess.SubprocessError) as error:row['error']=str(error)
                    results.append(row);save(out/'runs.json',results)
                    print(leaf.name, 'captured' if row['ok'] else row.get('error'), 'FPS gate',row.get('fpsGate'),flush=True)
    changed={arm:inventory(builds/arm)!=meta['arms'][arm]['files'] for arm in meta['arms']}
    profile_changed={p:sha(real/p)!=v for p,v in protected.items()}
    save(out/'integrity.json',{'packagesChanged':changed,'playerFilesChanged':profile_changed,'settingsSha256':hashlib.sha256(settings).hexdigest(),
                             'actualPresentationAvailable':False,'releaseAccepted':False})
    if any(changed.values()) or any(profile_changed.values()):raise ValueError('protected files changed')


def main():
    parser=argparse.ArgumentParser(description=__doc__);sub=parser.add_subparsers(dest='action',required=True)
    build=sub.add_parser('prepare')
    for name in ('package','baseline','compact','core','crossgen2','output'):build.add_argument('--'+name,type=Path,required=True)
    test=sub.add_parser('run');test.add_argument('--builds',type=Path,required=True);test.add_argument('--output',type=Path,required=True)
    args=parser.parse_args();(prepare if args.action=='prepare' else run)(args)


if __name__=='__main__':main()
