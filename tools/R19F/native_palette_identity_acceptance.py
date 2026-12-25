"""Original paired native palette predicates and actual ordinary-match topology."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from native_entry_palette_acceptance import generate as palette
from component_acceptance import ROOT

def generate(out,case='amber'):
    actor='cobalt' if case in ('cobalt','wrong-peer') else 'amber'
    palette(out/'base',actor)
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text())
    if case!='disabled':domain['sourceObjects']['rootIdentityPredicates']=True
    self_name,author=('Cobalt Prism','Red Workshop') if actor=='cobalt' else ('Amber Prism','Blue Workshop')
    enemy_name,enemy_author=('Amber Prism','Blue Workshop') if actor=='cobalt' else ('Cobalt Prism','Red Workshop')
    if case=='wrong-peer':author='Other Workshop'
    guard=(f'triggerall=name="{self_name.upper()}"\ntriggerall=enemy,authorname="{enemy_author.lower()}"\n'
           f'triggerall=enemy(0),name="{enemy_name}"\ntriggerall=TeamMode=Single\ntriggerall=TeamMode!=Simul\ntriggerall=NumEnemy=1\n')
    old=f'enemy(0),name="{enemy_name}"'
    invalid={'p2':f'p2name="{enemy_name}"','near':f'enemynear,name="{enemy_name}"',
             'index':f'enemy(1),name="{enemy_name}"','dynamic':'enemy,name=name','unquoted':'name=A'}
    if case in invalid:guard=guard.replace(old,invalid[case])
    if case=='count-call':guard=guard.replace('NumEnemy=1','NumEnemy()=1')
    if case=='quoted-mode':guard=guard.replace('TeamMode=Single','TeamMode="single"')
    if case=='mode-order':guard=guard.replace('TeamMode=Single','TeamMode>Single')
    if case=='wrong-mode':guard=guard.replace('TeamMode=Single','TeamMode=Tag')
    if case=='wrong-count':guard=guard.replace('NumEnemy=1','NumEnemy=2')
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for name in src.namelist():
            b=src.read(name)
            if name.endswith('/lantern.def'):
                rows=b.decode().splitlines();rows=[f'name="{self_name}"' if l.lower().startswith('name=') else f'author="{author}"' if l.lower().startswith('author=') else l for l in rows]
                if case=='missing':rows=[l for l in rows if not l.lower().startswith('author=')]
                b=('\n'.join(rows)+'\n').encode()
            if name=='Neutral/lantern.cns':
                t=b.decode();mark='triggerall=var(30)=9\n';assert t.count(mark)==1
                t=t.replace(mark,mark+guard)
                if case=='global-bank':
                    t=t.replace('[State -2, original pre-entry bank', '[State -2, unproved native mutable bank guard]\ntype=VarSet\ntrigger1=TeamMode=Single\nvar(11)=7\n[State -2, original pre-entry bank')
                b=t.encode()
            new.writestr(name,b)
    dp=out/'domain.json';dp.write_text(json.dumps(domain))
    fid='NativePrismCobalt' if actor=='cobalt' else 'NativePrismAmber'
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(home/'base/base/base/window/prelude/policy.json'),
        '--fighter-id',fid,'--visual-id',fid.lower(),'--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
