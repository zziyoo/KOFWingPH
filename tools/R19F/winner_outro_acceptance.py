"""Generate the owned F26/F29 bout from original source; never patch a generated plan.
Usage: python tools/R19F/winner_outro_acceptance.py --out <new-isolated-directory>
"""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile
from component_acceptance import ROOT, FIX as BASE, sff

CASES={False:ROOT/'tests/fixtures/r19-f26',True:ROOT/'tests/fixtures/r19-f29'}


def run_import(out, *, winner_source=None, round_end=False):
    case=CASES[round_end]
    out.mkdir(parents=True,exist_ok=False)
    archive=out/'winner-origin.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        z.writestr('LanternPilot/lantern.def',(BASE/'lantern.def').read_text()+'\nst=winner.cns\n')
        z.write(BASE/'lantern.cns','LanternPilot/lantern.cns')
        z.writestr('LanternPilot/winner.cns',(case/'winner.cns').read_text() if winner_source is None else winner_source)
        z.writestr('LanternPilot/lantern.air',(BASE/'lantern.air').read_text()+'\n'+(case/'winner.air').read_text())
        z.writestr('LanternPilot/lantern.sff',sff())
    dest=out/'generated'
    env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter'),'PYTHONDONTWRITEBYTECODE':'1'}
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),
        '--def-file','lantern.def','--source-domain',str(BASE/'domain.json'),'--policy',str(BASE/'policy.json'),
        '--fighter-id','LanternPilot','--visual-id','lantern-outro','--load-resources','--output',str(dest)],
        cwd=ROOT,env=env,check=True)
    return dest,json.loads((dest/'import-report.json').read_text())


def generate(out, *, round_end=False):
    dest,r=run_import(out,round_end=round_end)
    assert not r['gaps'] and r['winnerOutroLifecycle']['finalLinked'],r['gaps']
    assert r['installedInFighter']==[410,411] and all(c['finalLinked'] for c in r['objectComponents']['components'])
    assert 2216 in r['resourceDelivery']['actions'] and r['resourceDelivery']['decodedPages']>0
    if round_end:
        child,=[d for d in r['sourceObjectPlan']['definitions'] if d['sourceId']==83]
        assert child['lifetime']=='WinnerUntilRoundEnd' and not child['program']['controllers']
    return dest


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--out',type=Path,required=True)
    p.add_argument('--round-end',action='store_true',help='use the independently authored F29 round-end fixture')
    args=p.parse_args()
    print(generate(args.out,round_end=args.round_end))
