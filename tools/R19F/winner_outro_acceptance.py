"""Generate the owned F26/F29/F30/F31/F32/F33 bout from original source; never patch a generated plan.
Usage: python tools/R19F/winner_outro_acceptance.py --out <new-isolated-directory>
"""
import argparse
import json
import os
import re
from pathlib import Path
import subprocess
import sys
import zipfile
from component_acceptance import ROOT, FIX as BASE, sff

CASES={n:ROOT/f'tests/fixtures/r19-f{n}' for n in (26,29,30,31,32,33)}


def split_original_root_cmd(source):
    """The F31 fixture owns a CMD block; it is installed into the DEF's actual CMD member."""
    block=re.search(r'^\[Command\]\s*\n.*?(?=^\[Statedef\s)',source,re.M|re.S)
    if not block:return source,''
    return source[:block.start()]+source[block.end():],block[0]


def run_import(out, *, winner_source=None, round_end=False, branch_selector=False, root_animation=False, terminal_root=False, wait_helper=False):
    if sum((round_end,branch_selector,root_animation,terminal_root,wait_helper))>1:raise ValueError("choose only one original winner fixture variant")
    case=CASES[33 if wait_helper else 32 if terminal_root else 31 if root_animation else 30 if branch_selector else 29 if round_end else 26]
    out.mkdir(parents=True,exist_ok=False)
    archive=out/'winner-origin.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        z.writestr('LanternPilot/lantern.def',(BASE/'lantern.def').read_text()+'\nst=winner.cns\n')
        source=((CASES[31] if terminal_root else case)/'winner.cns').read_text() if winner_source is None else winner_source
        if root_animation or terminal_root or wait_helper:
            source,cmd=split_original_root_cmd(source)
            z.writestr('LanternPilot/lantern.cns',(BASE/'lantern.cns').read_text()+'\n'+cmd)
        else:
            z.write(BASE/'lantern.cns','LanternPilot/lantern.cns')
        z.writestr('LanternPilot/winner.cns',source)
        z.writestr('LanternPilot/lantern.air',(BASE/'lantern.air').read_text()+'\n'+(case/'winner.air').read_text())
        z.writestr('LanternPilot/lantern.sff',sff())
    dest=out/'generated'
    env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter'),'PYTHONDONTWRITEBYTECODE':'1'}
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),
        '--def-file','lantern.def','--source-domain',str(BASE/'domain.json'),'--policy',str(BASE/'policy.json'),
        '--fighter-id','LanternPilot','--visual-id','lantern-outro','--load-resources','--output',str(dest)],
        cwd=ROOT,env=env,check=True)
    return dest,json.loads((dest/'import-report.json').read_text())


def generate(out, *, round_end=False, branch_selector=False, root_animation=False, terminal_root=False, wait_helper=False):
    dest,r=run_import(out,round_end=round_end,branch_selector=branch_selector,root_animation=root_animation,terminal_root=terminal_root,wait_helper=wait_helper)
    assert not r['gaps'] and r['winnerOutroLifecycle']['finalLinked'],r['gaps']
    assert r['installedInFighter']==[410,411] and all(c['finalLinked'] for c in r['objectComponents']['components'])
    assert 2216 in r['resourceDelivery']['actions'] and r['resourceDelivery']['decodedPages']>0
    if round_end:
        child,=[d for d in r['sourceObjectPlan']['definitions'] if d['sourceId']==83]
        assert child['lifetime']=='WinnerUntilRoundEnd' and not child['program']['controllers']
    if branch_selector:
        assert {2216,2217,2218}<=set(r["resourceDelivery"]["actions"])
        assert r["sourceObjectPlan"]["winnerSelector"]["finishKinds"]==["Knockout","TimeOver"]
    if root_animation or terminal_root or wait_helper:
        assert {3116,3117,3118}<=set(r['resourceDelivery']['actions'])
        assert r['sourceObjectPlan']['winnerSelector']['finishKinds']==['Knockout']
    if wait_helper:
        assert r['sourceObjectPlan']['winnerWaitFor']=={'sourceId':93}
    if terminal_root or wait_helper:
        assert [b['branch'] for b in r['sourceObjectPlan']['winnerRootBranches'] if b.get('terminalHold')]==['fallback','left']
    return dest


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--out',type=Path,required=True)
    variant=p.add_mutually_exclusive_group()
    variant.add_argument('--round-end',action='store_true',help='use the independently authored F29 round-end fixture')
    variant.add_argument('--branch-selector',action='store_true',help='use the independently authored F30 winner branch fixture')
    variant.add_argument('--root-animation',action='store_true',help='use the independently authored F31 root animation fixture')
    variant.add_argument('--terminal-root',action='store_true',help='use the F32 authored finite-prefix/terminal -1 root AIR')
    variant.add_argument('--wait-helper',action='store_true',help='use the original F33 preexisting same-owner KO helper fixture')
    args=p.parse_args()
    print(generate(args.out,round_end=args.round_end,branch_selector=args.branch_selector,root_animation=args.root_animation,terminal_root=args.terminal_root,wait_helper=args.wait_helper))
