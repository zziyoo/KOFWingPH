"""Offline, no-admin launch of an isolated NewKOF diagnostic export with a temporary profile."""
from pathlib import Path
import argparse,hashlib,json,os,re,shutil,subprocess,sys,time
from trace_analyse import parse,report
def digest(path):
 with path.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest() if hasattr(hashlib,'file_digest') else sha_old(f)
def sha_old(f):
 h=hashlib.sha256()
 for a in iter(lambda:f.read(1<<20),b''):h.update(a)
 return h.hexdigest()
def main():
 p=argparse.ArgumentParser(description=__doc__)
 p.add_argument('--exe',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
 p.add_argument('--mode',choices=['pvp','training'],required=True)
 p.add_argument('--level',choices=['off','wall','main','full'],default='main')
 p.add_argument('--render-diagnostics',action='store_true',help='separate perturbing Godot render-query diagnosis, never an acceptance run')
 p.add_argument('--approved-settings-copy',type=Path)
 p.add_argument('--approved-bindings-copy',type=Path)
 a=p.parse_args()
 if os.name!='nt':p.error('Windows only; no headless substitution')
 e=a.exe.resolve(strict=True);o=a.out.resolve()
 if e.name.lower()!='newkof.exe' or e.parent.name.lower() in ('windows','windows-rollback') or not (e.parent/'NewKOF.pck').is_file():p.error('choose a separately exported isolation package: never official/rollback')
 if o.exists() or o.is_relative_to(e.parent) or e.is_relative_to(o):p.error('choose an empty, independent observation directory')
 rt=[e,e.parent/'NewKOF.pck']
 for f in ('NewKOF.dll','NewKOF.BattleCore.dll'):
    matches=list(e.parent.glob('data_NewKOF_*_x86_64/'+f))
    if len(matches)!=1:p.error('single self-contained compatible Windows runtime layout expected')
    rt.extend(matches)
 before={q.relative_to(e.parent).as_posix():digest(q) for q in rt}
 approved={}
 for path,name in [(a.approved_settings_copy,'settings.json'),(a.approved_bindings_copy,'input_bindings.json')]:
    if path is not None:
        path=path.resolve(strict=True);approved[name]=(path,digest(path))
 o.mkdir(parents=True)
 profile=o/'profile';dst=profile/'r'/'Godot'/'app_userdata'/'NewKOF';dst.mkdir(parents=True)
 settings={'schemaVersion':1,'language':'zh_CN'}
 (dst/'settings.json').write_text(json.dumps(settings),encoding='utf8')
 for n,(path,_) in approved.items():shutil.copyfile(path,dst/n)
 env={**os.environ,'APPDATA':str(profile/'r'),'LOCALAPPDATA':str(profile/'l')}
 # No headless, no fixed-step, no minimum quality change or elevated permission. Same default 60 gate.
 cmd=[str(e),'--disable-vsync','--max-fps','60','--rendering-method','forward_plus','--rendering-driver','vulkan',
      '--log-file',str(o/'client.log'),'--','--ui-maxfps=60','--ui-fps-audit','--ui-auto-start='+a.mode]
 cmd+=(['--ui-auto-stage=wing-cathedral','--ui-quit-frame=1500'] if a.mode=='pvp' else ['--ui-training-cycles=2','--ui-quit-frame=2300'])
 if a.render_diagnostics:cmd+=['--perf-probe','--perf-render']
 trace=o/'trace.tsv'
 if a.level!='off':cmd+=['--nk-stage-trace='+str(trace),'--nk-stage-trace-level='+a.level]
 started=time.monotonic()
 with (o/'console.log').open('wb') as console:
    run=subprocess.run(cmd,env=env,cwd=e.parent,stdout=console,stderr=subprocess.STDOUT,timeout=180)
 log=(o/'client.log').read_text(encoding='utf-8-sig',errors='replace')
 issues=[]
 if run.returncode:issues.append(f'process exit {run.returncode}')
 if not re.search(r'^Vulkan .*Forward\+.*NVIDIA',log,re.M|re.I):issues.append('not target NVIDIA Vulkan Forward+')
 expected=1 if a.mode=='pvp' else 3
 if log.count('[MvpScreen] Battle')!=expected:issues.append('wrong entry count')
 if a.mode=='training' and '[MvpCycle] done cycles=2 failures=0' not in log:issues.append('two same-process re-entries did not finish')
 if re.search(r'^(?:ERROR|USER ERROR|SCRIPT ERROR):',log,re.M):issues.append('errors in client log')
 if not before=={q.relative_to(e.parent).as_posix():digest(q) for q in rt}:issues.append('export fingerprint changed')
 if not all(digest(x)==v for x,v in approved.values()):issues.append('approved profile source changed')
 if (a.level!='off')!=trace.is_file():issues.append('trace enable/disable contract violated')
 if trace.is_file():
    try:
     tr=parse(trace.read_text(encoding='utf-8-sig'));result=report(tr)
     if not tr['qpc_verified']:issues.append('Windows monotonic direct QPC calibration did not verify')
     if len(result['entry_setup_ms'])!=expected or len(result['first_go_ticks'])!=expected:issues.append('trace missing entry or first-play marker')
     (o/'trace-summary.json').write_text(json.dumps(result,indent=2,ensure_ascii=False),encoding='utf8')
    except ValueError as err:issues.append(str(err))
 result={'scope':'NVIDIA Vulkan timing diagnosis only; not R17 gate','renderDiagnosticQueries':a.render_diagnostics,'expectedBattles':expected,'mode':a.mode,'level':a.level,'seconds':round(time.monotonic()-started,3),'hashes':before,'issues':issues}
 (o/'run.json').write_text(json.dumps(result,indent=2,ensure_ascii=False),encoding='utf8')
 print(json.dumps(result,ensure_ascii=False))
 return bool(issues)
if __name__=='__main__':raise SystemExit(main())
