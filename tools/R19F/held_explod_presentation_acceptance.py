"""Run the real Godot held-Explod scene against positive output and altered presentation metadata.
Mutations stay in small temporary copies of the ORIGINAL generated fixture, never a playable character.
"""
import argparse,json,os,shutil,subprocess,tempfile
from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]
SCENE='res://tests/GodotHudAcceptance/F59HeldExplodProbe.tscn'

def run(godot,generated,timeout=90):
    version=subprocess.check_output([str(godot),'--version'],text=True).strip()
    if not version.startswith('4.7.2.stable.mono.'):raise ValueError('This receipt requires official 4.7.2 Mono')
    cases=[('unmodified',None,None,True),('held_explicit_zero',3312,0,False),('held_explicit_one',3312,1,False),
           ('held_out_of_range',3312,123,False),('held_negative',3312,-1,False),('finite_explicit_zero',3311,0,True)]
    bad=[]
    for name,anim,marker,positive in cases:
        with tempfile.TemporaryDirectory(prefix='f59-held-visual-') as tmp:
            path=Path(tmp)/'generated';shutil.copytree(generated,path)
            manifest=path/'visual/manifest.json'
            if anim is not None:
                j=json.loads(manifest.read_text());row,=[a for a in j['actions'] if a['action']==anim]
                assert row['loop_start'] is None
                row['loop_start']=marker;manifest.write_text(json.dumps(j))
            cmd=[str(godot),'--headless','--path',str(ROOT),SCENE,'--',str(path)]
            result=subprocess.run(cmd,env={**os.environ,'GODOT_SILENCE_ROOT_WARNING':'1'},stdout=subprocess.PIPE,
                stderr=subprocess.STDOUT,text=True,timeout=timeout)
            success='F59_HELD_EXPLOD_GODOT_PASS checks=402 ' in result.stdout and result.returncode==0
            rejected=not success and result.returncode!=0 and ('Explod held-tail presentation' in result.stdout or 'Invalid AIR timeline' in result.stdout or 'Invalid optional MUGEN presentation' in result.stdout)
            print(name,'accepted' if success else 'rejected' if rejected else 'unexpected',flush=True)
            if not (success if positive else rejected):bad.append((name,result.stdout[-1800:]))
    if bad:raise AssertionError(bad)
    print(f'{len(cases)}/{len(cases)} actual manifest/runtime presentation controls')
if __name__=='__main__':
    a=argparse.ArgumentParser(description=__doc__);a.add_argument('--godot',required=True,type=Path);a.add_argument('--generated',required=True,type=Path)
    args=a.parse_args();run(args.godot.resolve(),args.generated.resolve())
