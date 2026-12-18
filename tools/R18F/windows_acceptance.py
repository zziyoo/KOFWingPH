
import json, os, pathlib, runpy, subprocess, sys, traceback
import argparse
parser=argparse.ArgumentParser(description='Run RB2, move list and legacy dunk cases on an isolated Windows Vulkan candidate.')
target=parser.add_mutually_exclusive_group(required=True)
target.add_argument('--package-dir',type=pathlib.Path)
target.add_argument('--source-project',type=pathlib.Path,help='Run current source with Godot instead of an exported package.')
parser.add_argument('--godot',type=pathlib.Path,help='Mono console engine; required with --source-project')
parser.add_argument('--output',type=pathlib.Path,required=True)
args=parser.parse_args()
source=pathlib.Path(__file__).resolve().parents[2]
root=args.output.resolve()
root.mkdir(parents=True,exist_ok=False)
if args.source_project:
    if not args.godot:parser.error('--source-project requires --godot')
    source=args.source_project.resolve()
    exe=args.godot.resolve()
    assert (source/'project.godot').is_file() and exe.is_file()
else:
    exe=args.package_dir.resolve()/'NewKOF.exe'
    assert exe.is_file() and exe.with_suffix('.pck').is_file()
os.chdir(source)
actual_run = subprocess.run
def native_command(argv, *a, **kw):
    command = list(argv)
    idx = command.index('--log-file')
    game_log = pathlib.Path(command[idx+1])
    profile = game_log.parent / ('godot-' + game_log.stem)
    settings = profile/'roaming'/'Godot'/'app_userdata'/'NewKOF'
    settings.mkdir(parents=True)
    (settings/'settings.json').write_text(json.dumps({'schemaVersion':1,'language':'zh_CN'}), encoding='utf-8')
    env = dict(os.environ, APPDATA=str(profile/'roaming'), LOCALAPPDATA=str(profile/'local'))
    kw.pop('env',None)
    i = command.index('--path')
    if args.source_project:command[i+1]=str(source)
    else:del command[i:i+2]
    command[command.index('--headless'):command.index('--headless')+1] = ['--rendering-method','forward_plus','--rendering-driver','vulkan','--audio-driver','Dummy','--disable-vsync']
    info = subprocess.STARTUPINFO()
    info.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    info.wShowWindow = subprocess.SW_HIDE
    kw.pop('timeout',None)
    (game_log.with_suffix('.args.json')).write_text(json.dumps(command,ensure_ascii=False),encoding='utf-8')
    with game_log.with_suffix('.console.log').open('w',encoding='utf-8') as console:
        kw['stdout']=console
        result=actual_run(command,*a,**kw,env=env,cwd=source if args.source_project else exe.parent,startupinfo=info,timeout=90)
    if game_log.exists():
        lines=game_log.read_text(encoding='utf-8-sig')
        if 'Vulkan ' not in lines or 'Forward+' not in lines:
            raise RuntimeError(f'No Vulkan Forward+ proof in {game_log.name}')
    return result
subprocess.run=native_command
import concurrent.futures
original_pool=concurrent.futures.ThreadPoolExecutor
class SequentialPool(original_pool):
    def __init__(self, max_workers=None, *args, **kw):
        super().__init__(1,*args,**kw)
concurrent.futures.ThreadPoolExecutor=SequentialPool
runs = [('tools/R18F/client_smoke.py','windows-rb2-moves'),('tools/R18F/ui_smoke.py','windows-rb2-ui'),('tools/R18D/dunk_client_smoke.py','windows-rb2-legacy')]
all_results=[]
for script,label in runs:
    sys.argv=[script,'--godot',str(exe),'--out',str(root/label)]
    try:
        runpy.run_path(str(source/script),run_name='__main__')
        status=0
    except SystemExit as e:
        status=e.code
    except Exception:
        traceback.print_exc()
        status=1
    all_results.append([label,status])
    print(label,status,flush=True)
(root/'windows-rb2-results.json').write_text(json.dumps(all_results),encoding='utf-8')
raise SystemExit(int(any(code for _,code in all_results)))
