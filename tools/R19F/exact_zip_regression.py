"""Reimport archived authored ZIP bytes and compare every generated product byte for byte.

The reference directory contains the eight original acceptance cases, not private fighters.
Runtime receipts are observations and are compared by acceptance_suite separately.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys

ROOT=Path(__file__).resolve().parents[2]
CASES=('f23','f25','f26','f29','f30','f31','f32','f33')


def check(reference,out,inputs_root=ROOT,baseline=None):
    out.mkdir(parents=True,exist_ok=False)
    receipts=[]
    for case in CASES:
        old=reference/case
        archive=old/('lantern-pilot-owned.zip' if case in ('f23','f25') else 'winner-origin.zip')
        dest=out/case
        cmd=[sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive.resolve()),
             '--def-file','lantern.def','--source-domain',str((inputs_root/'tests/fixtures/r19-f23/domain.json').resolve()),
             '--policy',str((inputs_root/'tests/fixtures/r19-f23/policy.json').resolve()),'--fighter-id','LanternPilot',
             '--visual-id','lantern-pilot-component' if case in ('f23','f25') else 'lantern-outro',
             '--load-resources','--output',str(dest.resolve())]
        def run(compiler,args,log):
            with log.open('w',encoding='utf-8') as stream:
                subprocess.run(args,cwd=compiler,env={**os.environ,'PYTHONPATH':str(compiler/'tools/MugenImporter')},
                               stdout=stream,stderr=subprocess.STDOUT,check=True)
        run(ROOT,cmd,out/(case+'.log'))
        expected_dir=old/'generated'
        if baseline is not None:
            expected_dir=(out/'baseline'/case).resolve()
            run(baseline.resolve(),cmd[:-1]+[str(expected_dir)],out/(case+'-baseline.log'))
        # These three receipts are emitted by runtime tools, never by the importer.
        observations={'core-execution.json','winner-outro-core-receipt.json',
                      'winner-selector-core-receipt.json','winner-root-core-receipt.json'}
        def products(folder):
            return {p.relative_to(folder).as_posix():p.read_bytes() for p in folder.rglob('*')
                    if p.is_file() and p.name not in observations}
        expected=products(expected_dir);actual=products(dest)
        if not expected or actual.keys()!=expected.keys():
            raise AssertionError(f'{case}: product set changed: {actual.keys() ^ expected.keys()}')
        changed=[n for n in expected if expected[n]!=actual[n]]
        if changed:raise AssertionError(f'{case}: changed exact ZIP products: {changed}')
        sha=lambda b:hashlib.sha256(b).hexdigest()
        receipts.append({'case':case,'archiveSHA256':sha(archive.read_bytes()),
                         'products':{n:sha(actual[n]) for n in sorted(actual)}})
    body={'cases':receipts,'exactProductSets':len(receipts)}
    (out/'exact-zip-receipt.json').write_text(json.dumps(body,indent=2),encoding='utf-8')
    print(f'{len(receipts)}/8 archived ZIP product sets byte-identical')
    return body


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--reference',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    p.add_argument('--inputs-root',type=Path,default=ROOT,help='checkout containing the original policy/domain bytes')
    p.add_argument('--baseline',type=Path,help='reimport with this baseline on the same host before byte comparison')
    a=p.parse_args();check(a.reference,a.out,a.inputs_root,a.baseline)
