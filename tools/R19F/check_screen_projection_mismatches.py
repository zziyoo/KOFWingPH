"""Exercise mismatched visual resources with actual Godot; only use generated original fixture directories."""
import argparse,json,shutil,subprocess,tempfile
from pathlib import Path

def check(godot,project,a,b):
    with tempfile.TemporaryDirectory() as tmp:
        tmp=Path(tmp)
        for key in ('coordinate-basis','frame-offset','time-same-total','other-sprite','wrong-axis','wrong-size','wrong-page','same-size-rect','wrong-sff','wrong-act','flip','loopstart','duplicate-action','extra-element-field','binding-layer'):
            # Read no player config; only one generated neutral test package is staged per mismatch.
            case=tmp/key;case.mkdir();vis=case/'visual';vis.mkdir()
            for item in ('fighter.json','source-object-plan.json'):shutil.copyfile(a/item,case/item)
            for item in ('binding.json','manifest.json','atlas-000.png'):shutil.copyfile(a/'visual'/item,vis/item)
            p=vis/('binding.json' if key.startswith('binding-') else 'manifest.json');obj=json.loads(p.read_text())
            if key=='binding-layer':obj['clips']['sourceExplod_3392']['layer']=1
            else:
                act=next(x for x in obj['actions'] if x['action']==3392)
                f=act['frames'][0];sp=obj['sprites'][f['sprite_index']]
                if key=='coordinate-basis':obj['localcoord']=640
                if key=='frame-offset':f['x']+=1
                if key=='time-same-total':
                    # Alter two finite elements without changing their total or number.
                    other=next(x for x in obj['actions'] if x['action']==3391)
                    other['frames'][0]['time']+=1;other['frames'][1]['time']-=1
                if key=='other-sprite':
                    other=obj['sprites'][next(i for i,s in enumerate(obj['sprites']) if s['group']==sp['group'] and s['image']!=sp['image'])]
                    f.update(group=other['group'],image=other['image'],sprite_index=other['index'])
                if key=='wrong-axis':sp['origin_x']+=2
                if key=='same-size-rect':
                    other,=[v for v in obj['sprites'] if (v['group'],v['image'])==(1800,3)]
                    assert (sp['group'],sp['image'])==(1800,2) and all(sp['region'][n]==other['region'][n] for n in ('w','h'))
                    sp['region'].update({n:other['region'][n] for n in ('page','x','y')})
                if key=='wrong-page':sp['region']['page']+=1
                if key=='wrong-sff':obj['sources']['sff_sha256']='0'*64
                if key=='wrong-act':obj['sources']['act_sha256']='0'*64
                if key=='wrong-size':sp['region']['w']-=1
                if key=='flip':f['flip']='H'
                if key=='duplicate-action':obj['actions'].append(dict(act))
                if key=='extra-element-field':f['blend']='A'
                if key=='loopstart':act['loop_start']=0
            p.write_text(json.dumps(obj))
            run=subprocess.run([str(godot),'--headless','--path',str(project),'tests/GodotHudAcceptance/F59ScreenEffectProbe.tscn','--',str(case),str(b)],
                               stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,timeout=120)
            if run.returncode!=1 or 'F59_SCREEN_EFFECT_PASS' in run.stdout or not any(s in run.stdout for s in ('Unproved screen Explod','Stale screen Explod')):
                raise ValueError(f'{key}: unexpected {run.returncode}: {run.stdout[:1600]}')
            print('correctly rejected',key,flush=True)
    print('15/15 independently altered visual bindings or manifests rejected; no GPU claim')
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--godot',required=True,type=Path);p.add_argument('--project',required=True,type=Path);p.add_argument('--wide',required=True,type=Path);p.add_argument('--both',required=True,type=Path)
    a=p.parse_args();check(*(getattr(a,k).resolve() for k in ('godot','project','wide','both')))
