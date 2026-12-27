"""Generate local ground reaction source products from two authorized actual archives.
Output products stay private; only proof counts and fixed digests are public.
"""
import argparse,json,sys
from pathlib import Path
P=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(P/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.common_states import compile_ground_hit,compile_guard,compile_guard_hit
from mugen_importer.common_walk import program
from mugen_importer.source_ir import build_ir
from mugen_importer import common_states as common
from hashlib import sha256
PINS={'KyoOrochiType':'f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb',
      'Krizalid':'f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'}
def run(archive,engine,out):
    paths={sha256(p.read_bytes()).hexdigest():p for p in archive.glob('*.zip')}
    out.mkdir(exist_ok=False,parents=True)
    for name,digest in PINS.items():
        src,air,gaps,_=archive_inputs(paths[digest],ikemen_root=engine)
        if gaps:raise ValueError('archive gap')
        products={'ground':compile_ground_hit(src,air,engine),'guard':compile_guard(src,air,engine),'guardHit':compile_guard_hit(src,air,engine)}
        if name=='KyoOrochiType':products['walk']=common.compile_walk(src,air)
        for kind,p in products.items():
            if p['dependencyClosed'] or p['finalLinked']:raise ValueError('unexpected link')
            (out/f'{name}.{kind}.json').write_text(json.dumps(p,ensure_ascii=False,indent=2))
        print(name,','.join(products),flush=True)
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args()
    try:run(a.archives,a.engine,a.out)
    except Exception as e:p.exit(1,'Actual source product rejected: '+type(e).__name__+'\n')
