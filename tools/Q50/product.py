import argparse,json,sys
from pathlib import Path
from hashlib import sha256
ROOT=Path(__file__).resolve().parents[2];sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.actual_neutral import compile_neutral
PIN='f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb'
def main():
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True);p.add_argument('--walk',action='store_true');p.add_argument('--attack',action='store_true');p.add_argument('--contact',action='store_true');p.add_argument('--settle',action='store_true');p.add_argument('--recover',action='store_true');p.add_argument('--near',action='store_true');p.add_argument('--near-set',action='store_true');p.add_argument('--near-session',action='store_true');p.add_argument('--mixed-session',action='store_true');a=p.parse_args()
    source=next(f for f in a.archives.glob('*.zip') if sha256(f.read_bytes()).hexdigest()==PIN)
    s,air,gaps,prov=archive_inputs(source,ikemen_root=a.engine)
    if gaps:raise ValueError('Unresolved quiet source')
    if a.near_session:a.near_set=True
    if a.near or a.near_set or a.mixed_session:a.recover=True
    result=compile_neutral(s,air,prov,quiet_source=True,quiet_walk=a.walk or a.attack or a.contact or a.settle or a.recover,quiet_attack=a.attack or a.contact or a.settle or a.recover,normal200=a.attack or a.contact or a.settle or a.recover,contact200=a.contact or a.settle or a.recover,settle200=a.settle or a.recover,recover200=a.recover,session200=a.near_session or a.mixed_session,quiet_near205=a.near,ikemen_root=a.engine)
    if a.near_set:
        if a.near:raise ValueError("ambiguous near profile")
        near=compile_neutral(s,air,prov,quiet_source=True,quiet_walk=True,quiet_attack=True,normal200=True,contact200=True,settle200=True,recover200=True,session200=a.near_session or a.mixed_session,quiet_near205=True,ikemen_root=a.engine)
        result=dict(actualNormalSet="quiet-near-far-session-v1" if a.near_session else "quiet-near-far-recovery-v1",profiles=[result,near])
    with a.out.open('x',encoding='utf8') as f:json.dump(result,f,ensure_ascii=False,separators=(',',':'))
    print([[(r['state'],len(r['controllers'])) for r in profile['states']] for profile in result.get('profiles',[result])])
if __name__=='__main__':main()
