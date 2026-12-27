import argparse,json,sys
from pathlib import Path
from hashlib import sha256
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.actual_neutral import compile_neutral
PIN='f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'
def main():
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True);p.add_argument('--normal200',action='store_true');p.add_argument('--contact200',action='store_true');p.add_argument('--settle200',action='store_true');p.add_argument('--recover200',action='store_true');p.add_argument('--session200',action='store_true');p.add_argument('--session230',action='store_true');p.add_argument('--sessionSet',action='store_true');p.add_argument('--sessionNearSet',action='store_true');a=p.parse_args()
    try:
        source=next(p for p in a.archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PIN)
        s,air,gaps,prov=archive_inputs(source,ikemen_root=a.engine)
        if gaps:raise ValueError('archive dependency')
        if a.sessionSet or a.sessionNearSet:
            if a.sessionSet and a.sessionNearSet or any((a.normal200,a.contact200,a.settle200,a.recover200,a.session200,a.session230)):raise ValueError('ambiguous profile selection')
            program=dict(actualNormalSet='two-far-one-near-session-v1' if a.sessionNearSet else 'two-far-normal-session-v1',profiles=[compile_neutral(s,air,prov,normal200=True,contact200=True,settle200=True,recover200=True,session200=True,attack230=k==230,attack201=k==201,ikemen_root=a.engine) for k in ((200,230,201) if a.sessionNearSet else (200,230))])
        else:program=compile_neutral(s,air,prov,normal200=a.normal200 or a.contact200 or a.settle200 or a.recover200 or a.session200 or a.session230,contact200=a.contact200 or a.settle200 or a.recover200 or a.session200 or a.session230,settle200=a.settle200 or a.recover200 or a.session200 or a.session230,recover200=a.recover200 or a.session200 or a.session230,session200=a.session200 or a.session230,attack230=a.session230,ikemen_root=a.engine)
        with a.out.open('x',encoding='utf8') as f:json.dump(program,f,ensure_ascii=False,separators=(',',':'))
        print('source-owned controller sites',[[ (k['state'],len(k['controllers'])) for k in x['states']] for x in program.get('profiles',[program])])
    except Exception as exc:p.exit(1,'Actual neutral product refused: '+type(exc).__name__+'\n')
if __name__=='__main__':main()
