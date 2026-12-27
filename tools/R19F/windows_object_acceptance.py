"""Run the generated owned fixture in the actual duel entry; cloud headless is explicitly NOT Vulkan acceptance."""
import argparse, hashlib, json, os, re, shutil, stat, subprocess, sys, uuid
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.air import parse_air
FIX=ROOT/'tests/fixtures/r19-f6'
ART=ROOT/'tools/R19F/art/atlas-000.png'
CASES=('body-hit','body-guard','body-whiff','body-break','root-direct','root-latch')
def read(p): return json.loads(p.read_text(encoding='utf-8-sig'))
def write(p,x): p.write_text(json.dumps(x,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def rows(log,kind): return [dict(x.split('=',1) for x in line.split()[1:] if '=' in x) for line in log.splitlines() if line.startswith('['+kind+']')]
class OwnedLeaves:
    """Reserve private leaves exclusively; never recursively remove directories or follow reparse points."""
    def __init__(self,root,vid):
        if not re.fullmatch(r'r19f6-[a-z0-9]+',vid): raise ValueError('unexpected preview identity')
        self.root=root.resolve(strict=True); self.preview=self.root/'data'/'imported-characters'/vid
        self.cache_dir=self.root/'.godot'/'imported'; self.leaves=[]; self.preview_id=None
    @staticmethod
    def regular(entry):
        return not (stat.S_ISLNK(entry.st_mode) or getattr(entry,'st_file_attributes',0) & getattr(stat,'FILE_ATTRIBUTE_REPARSE_POINT',1024))
    @staticmethod
    def identity(entry): return (entry.st_dev,entry.st_ino)
    def checked_dir(self,path,allow_missing=False):
        parts=path.relative_to(self.root).parts; current=self.root
        if '..' in parts: raise ValueError('path traversal')
        for part in parts:
            current=current/part
            try: info=current.lstat()
            except FileNotFoundError:
                if allow_missing: continue
                raise
            if not self.regular(info) or not stat.S_ISDIR(info.st_mode): raise ValueError(f'not an ordinary directory: {current}')
        if path.resolve(strict=not allow_missing)!=path: raise ValueError(f'unexpected resolved directory: {path}')
    def mkdir(self,path):
        if path not in (self.cache_dir,self.preview.parent): raise ValueError('out-of-scope directory')
        self.checked_dir(path,allow_missing=True); path.mkdir(parents=True,exist_ok=True); self.checked_dir(path)
    def create_preview(self):
        self.mkdir(self.preview.parent); self.preview.mkdir(exist_ok=False); self.checked_dir(self.preview)
        self.preview_id=self.identity(self.preview.lstat())
    def validate(self,path,parent):
        if parent not in (self.preview,self.cache_dir) or path.parent!=parent: raise ValueError(f'out-of-scope leaf: {path}')
        self.checked_dir(parent)
        if path.resolve(strict=False).parent!=parent.resolve(strict=True): raise ValueError('leaf outside its permitted parent')
        if parent==self.preview and self.preview_id!=self.identity(parent.lstat()): raise ValueError('preview directory replaced')
    def copy(self,source,dest,parent):
        self.validate(dest,parent)
        with dest.open('xb') as target:
            self.leaves.append((dest,parent,self.identity(os.fstat(target.fileno()))))
            with source.open('rb') as stream: shutil.copyfileobj(stream,target)
    def cleanup(self):
        # If another process replaced a path, fail closed. Unknown files are never removed.
        for dest,parent,expected in reversed(self.leaves):
            self.validate(dest,parent); info=dest.lstat()
            if not self.regular(info) or not stat.S_ISREG(info.st_mode) or expected!=self.identity(info):
                raise ValueError(f'will not remove a replaced leaf: {dest}')
            dest.unlink()
        if self.preview_id is not None:
            self.checked_dir(self.preview)
            if self.identity(self.preview.lstat())!=self.preview_id: raise ValueError('preview directory replaced')
            if not any(self.preview.iterdir()): self.preview.rmdir()
def make_visual(out,generated,visual_id,air_file=None):
    # AIR group/image identity is authoritative. Only listed positive source images are legal.
    actions,errors=parse_air((air_file or FIX/'combat.air').read_text()); assert not errors,errors
    rectangles=[(0,88,20,83),(88,88,20,83),(176,54,15,38),(230,54,15,38),(284,88,20,83),(372,88,20,83),(460,88,20,83)]
    sprites=[dict(group=1800,image=i,origin_x=ox,origin_y=oy,region=dict(page=0,x=x,y=0,w=w,h=88)) for i,(x,w,ox,oy) in enumerate(rectangles)]
    for act in actions:
        for fr in act['frames']:
            g,i=fr['group'],fr['image']
            if g>=0 and (g!=1800 or i not in range(4)):raise ValueError((g,i))
            fr['sprite_index']=i if g>=0 else None
    binding=read(generated/'binding.json')
    # Project-owned presentation only: ordinary standing/guard/reaction/travel poses are
    # separate art, not a replacement for missing source AIR frames or a display fallback.
    for i,name,idx in [(0,'idle',0),(1,'guard',4),(2,'hurt',5),(3,'walk',6)]:
        action=90000+i
        actions.append(dict(action=action,loop_start=0,frames=[dict(group=1800,image=idx,x=0,y=0,time=1,flip='',sprite_index=idx)]))
        binding['clips'][name]=dict(action=action,clock='phase',loop=True)
    binding['states'].update(Standing='idle',Blockstun='guard',Hitstun='hurt',Walking='walk')
    assert binding['fallback'] is None and binding['clips']['sourceObject_1804']['action']==1804
    binding['visualId']=visual_id
    out.mkdir(parents=True,exist_ok=False);write(out/'binding.json',binding)
    write(out/'manifest.json',dict(localcoord=320,sprites=sprites,actions=actions));shutil.copy2(ART,out/'atlas-000.png')
def script(name,seat):
    menu=['1:down:Key1','2:up:Key1','5:down:J','6:up:J','7:down:Comma','8:up:Comma','9:down:Enter','10:up:Enter']
    # Event times are relative to render frame 22, as in the native public rehearsal entry.
    def add(key,owner,f,last=None):
        k={'A':('J','Comma'),'B':('U','Slash'),'F':('D','Left'),'BACK':('A','Right')}[key][owner]
        menu.extend([f'{22+f}:down:{k}',f'{22+(f+1 if last is None else last)}:up:{k}'])
    dist={'body-hit':40,'body-guard':40,'body-whiff':100,'body-break':60,'root-direct':30,'root-latch':30}[name]
    if name in ('body-hit','body-guard','body-whiff','body-break','root-latch'):add('B',seat,6)
    if name=='body-guard':add('BACK',1-seat,7,19)
    if name=='body-break':
        for n in range(3,29,2):add('F',1-seat,n);add('A',1-seat,n)
    if name in ('root-direct','root-latch'):
        n=9 if name=='root-direct' else 8;add('F',seat,n);add('A',seat,n)
    return dist,menu
def assess(text,seat,case,headless,code,global_chain=False):
    contacts=rows(text,'SourceObjectContact'); poses=rows(text,'SourceObjectRender'); objects=rows(text,'SourceObjectAudit')
    hp=rows(text,'MoveAudit');actor=[r for r in hp if r['fighter']==str(seat)];other=[r for r in hp if r['fighter']==str(1-seat)]
    changes=lambda seq:[int(x['health'])-int(y['health']) for x,y in zip(seq,seq[1:]) if x['health']!=y['health']]
    expected={'body-hit':[18],'body-guard':[2],'body-whiff':[],'body-break':[],'root-direct':[15],'root-latch':[18,16 if global_chain else 14]}[case]
    vals=[(r['incoming'],r['blocked'],int(r['damage']),r['destroyed']) for r in contacts]
    receipt={'body-hit':[('False','False',18,'False')],'body-guard':[('False','True',2,'False')],'body-whiff':[],
        'body-break':[('True','False',15,'False'),('True','False',9,'True')],'root-direct':[],'root-latch':[('False','False',18,'False')]}[case]
    has_body=case!='root-direct';owned=all(r.get('owner')==str(seat) and r.get('action')=='1804' and
        r.get('clip')=='sourceObject_1804' and r.get('visible')=='True' and r.get('sprite') in ('1800,2','1800,3') for r in poses)
    errors=[l for l in text.splitlines() if l.startswith(('ERROR:','SCRIPT ERROR:')) or 'fallback=geometry' in l or 'geometric fallback' in l]
    sprite_rows=rows(text,'SpriteRenderAudit')
    checks=dict(process=code==0 and not errors, actualDuel=bool(actor) and bool(other),
        helpers={r['owner'] for r in objects if r['source']=='61' and r['programState']=='801'}=={'0','1'},
        root181=any(r['move']=='F6OwnedState181' for r in actor)==has_body,
        root188=any(r['move']=='F6OwnedState188' for r in actor)==(case in ('root-direct','root-latch')),
        helperWrites=(case not in ('root-direct','root-latch') or any(r['source']=='61' and r['owner']==str(seat) and r['vars']!='var(2):0' for r in objects)),
        actualBody=not has_body or any(r['programState']=='802' and r['source']=='62' and r['owner']==str(seat) for r in objects),
        realFighterSprites=bool(sprite_rows) and not any(r.get('sprite_selected')!='True' for r in sprite_rows),
        exactDamage=changes(other)==expected and changes(actor)==[],exactContacts=vals==receipt,
        ownerAndSprite=owned and bool(poses)==has_body,
        activeArtwork=all(r['sprite']=='1800,3' for r in poses if int(r['active'])>0),authoredAIR=not has_body or any(r['sprite']=='1800,3' for r in poses),
        retirement=bool(objects) and all(r['source']=='61' for r in objects if r['frame']==objects[-1]['frame']))
    if not headless: checks['windowsVulkan']=os.name=='nt' and 'Vulkan ' in text and 'Forward+' in text
    return dict(ok=all(checks.values()),checks=checks,targetHealthChanges=changes(other),receipts=vals,errors=errors[:8],renderedFrames=len(poses))
def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--godot',required=True,type=Path);p.add_argument('--out',required=True,type=Path)
    p.add_argument('--global-chain',action='store_true',help='run F9 live root/object chain instead of F6');p.add_argument('--cloud-headless',action='store_true');p.add_argument('--case',choices=CASES,action='append');a=p.parse_args()
    if os.name!='nt' and not a.cloud_headless:p.error('Windows Vulkan is required except explicitly labeled --cloud-headless diagnostic.')
    out=a.out.resolve();out.mkdir(parents=True,exist_ok=False);godot=str(a.godot.resolve())
    env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter'),'APPDATA':str(out/'roaming'),'LOCALAPPDATA':str(out/'local'),
         'XDG_DATA_HOME':str(out/'xdg-data'),'XDG_CONFIG_HOME':str(out/'xdg-config'),'XDG_CACHE_HOME':str(out/'xdg-cache')}
    if env.get('DOTNET_ROOT'): env['PATH']=env['DOTNET_ROOT']+os.pathsep+env.get('PATH','')
    generated=out/'generated';fixture=ROOT/'tests/fixtures/r19-f9' if a.global_chain else FIX
    cns=fixture/('chain.cns' if a.global_chain else 'combat.cns');air=fixture/('global.air' if a.global_chain else 'combat.air')
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--source',str(cns),'--air',str(air),
        '--policy',str(ROOT/'tests/fixtures/generic-import/policy.json'),'--fighter-id','F6Owned','--visual-id','f6-owned',
        '--source-domain',str(fixture/'domain.json'),'--output',str(generated)],cwd=ROOT,env=env,check=True)
    # Import just this 548x88 original page in a miniature throwaway project, not the real asset tree.
    vid='r19f6-'+uuid.uuid4().hex[:12]; rel=Path('data/imported-characters')/vid
    mini=out/'isolated-art-import';mini.mkdir();(mini/'project.godot').write_text('config_version=5\n[application]\nconfig/name="F6OwnedArt"\n')
    make_visual(mini/rel,generated,vid,air)
    subprocess.run([godot,'--headless','--editor','--path',str(mini),'--import','--log-file',str(out/'art-import.log')],
                   cwd=mini,env=env,check=True,stdout=subprocess.DEVNULL,timeout=60)
    texpath=(mini/rel/'atlas-000.png.import').read_text(encoding='utf-8-sig')
    import_paths=re.findall(r'^path(?:\.[a-z0-9_]+)?="res://([^"]+)"',texpath,re.M)
    if not import_paths or any(not re.fullmatch(r'\.godot/imported/atlas-000\.png-[0-9a-f]{32}\.ctex',f) for f in import_paths):
        raise ValueError('unexpected isolated atlas import path')
    scoped=OwnedLeaves(ROOT,vid); results=[]
    try:
        scoped.create_preview()
        for name in ('atlas-000.png','manifest.json','binding.json','atlas-000.png.import'):
            scoped.copy(mini/rel/name,scoped.preview/name,scoped.preview)
        scoped.mkdir(scoped.cache_dir)
        for f in import_paths: scoped.copy(mini/f,ROOT/f,scoped.cache_dir)
        write(out/'fingerprints.json',{str(p.name):sha(p) for p in [generated/'fighter.json',generated/'source-object-plan.json',generated/'binding.json',
            cns,air,ART,ROOT/'.godot/mono/temp/bin/Debug/NewKOF.dll',ROOT/'core/BattleCore/bin/Debug/net8.0/NewKOF.BattleCore.dll']})
        for case in a.case or CASES:
            for seat in (0,1):
                folder=out/f'{case}-p{seat+1}';folder.mkdir();log=folder/'game.log';d,keys=script(case,seat)
                flags=['--headless','--quit-after','80'] if a.cloud_headless else ['--rendering-method','forward_plus','--rendering-driver','vulkan']
                args=[godot,*flags,'--path',str(ROOT),'--audio-driver','Dummy','--disable-vsync','--fixed-fps','60','--resolution','960x540',
                      '--log-file',str(log),'--','--frozen-default-bindings','--capture-input-only','--move-audit','--sprite-frame-audit',
                      '--source-object-audit',f'--duel={d}',f'--shot={folder/"final.png"}',f'--shotframes={120 if a.cloud_headless else 78}']
                for n in (1,2):
                    args += [f'--p{n}-fighter-file={generated/"fighter.json"}',f'--p{n}-object-plan={generated/"source-object-plan.json"}',f'--p{n}-visual={vid}']
                if not a.cloud_headless and case=='body-hit':args += [f'--capture-dir={folder/"frames"}','--capture-start=29','--capture-end=36']
                args += ['--renderkey='+k for k in keys]
                write(folder/'args.json',args)
                with (folder/'console.log').open('w',encoding='utf-8') as console:
                    proc=subprocess.run(args,cwd=ROOT,env=env,stdout=console,stderr=subprocess.STDOUT,timeout=90)
                text=log.read_text(encoding='utf-8-sig') if log.is_file() else ''
                item=assess(text,seat,case,a.cloud_headless,proc.returncode,a.global_chain)
                if not a.cloud_headless and case=='body-hit':
                    frames=list((folder/'frames').glob('*.png'))
                    item['checks']['capturedLiveFrames']=len(frames)==8 and all(p.stat().st_size>100 for p in frames)
                    item['ok']=all(item['checks'].values())
                results.append(dict(case=case,seat=seat,**item));write(out/'summary.json',dict(platform='cloud-headless' if a.cloud_headless else 'Windows-Vulkan',cases=results))
                print(case,seat,'PASS' if item['ok'] else 'FAIL',item['targetHealthChanges'],item['receipts'],flush=True)
    finally:
        scoped.cleanup()
    return 0 if all(r['ok'] for r in results) else 1
if __name__=='__main__':raise SystemExit(main())
