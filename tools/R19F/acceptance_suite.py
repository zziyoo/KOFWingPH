"""Same-host baseline comparison plus unchanged original graph regressions and new full configuration."""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[2]

def project_stack(trace):
    # Tiered JIT may inline IO/reflection framework frames differently between
    # two test processes. Keep every project call frame; retain raw traces too.
    frames=[line for line in trace.splitlines() if line.lstrip().startswith('at NewKOF.') or ' in WORKSPACE/' in line or ' in WORKSPACE\\' in line]
    if trace and not frames:raise ValueError('failure stack has no attributable project frames')
    return '\n'.join(frames)

def test_environment(inherited, root, args):
    env={**inherited,'PYTHONPATH':str(root/'tools/MugenImporter'),'PYTHONDONTWRITEBYTECODE':'1'}
    # Compare exact project frames, not timing-dependent mixtures of tier-0
    # and optimized JIT frames. This affects the test processes only.
    if args[:2]==['dotnet','test']:
        env.update(DOTNET_TieredCompilation='0', COMPlus_TieredCompilation='0')
    return env

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--baseline',type=Path,required=True);p.add_argument('--out',type=Path,required=True);p.add_argument('--reuse-full-tests',action='store_true')
    a=p.parse_args();out=a.out.resolve();out.mkdir(parents=True,exist_ok=a.reuse_full_tests);baseline=a.baseline.resolve()
    def run(root,args,log,allow_failure=False):
        log.parent.mkdir(parents=True,exist_ok=True)
        env=test_environment(os.environ,root,args)
        with log.open('w',encoding='utf-8') as stream:
            result=subprocess.run(args,cwd=root,env=env,stdout=stream,stderr=subprocess.STDOUT)
        if result.returncode and not allow_failure:raise RuntimeError(f'failed {args}: {log}')
    def normalize(text):
        for root in sorted((ROOT,baseline),key=lambda p:len(str(p)),reverse=True):text=text.replace(str(root),'WORKSPACE').replace(str(root).replace('\\','/'),'WORKSPACE')
        return re.sub(r':line \d+',':line N',text)
    counts={};python={};core={};raw_core={}
    for tag,root in [('baseline',baseline),('candidate',ROOT)]:
        if not a.reuse_full_tests:run(root,['dotnet','test','tests/BattleCore.Tests','-c','Release','--logger','trx;LogFileName=core.trx','--results-directory',str(out/tag)],out/tag/'core.log',True)
        trx=ET.parse(out/tag/'core.trx');results=trx.findall('.//{*}UnitTestResult')
        assert len(results)>4600 and all(r.get('outcome') in ('Passed','Failed') for r in results)
        issues={r.get('testName'):{key:normalize(r.find('.//{*}'+key).text or '') if r.find('.//{*}'+key) is not None else ''
                    for key in ('Message','StackTrace')} for r in results if r.get('outcome')=='Failed'}
        assert len(issues)==sum(r.get('outcome')=='Failed' for r in results),'duplicate failed test names'
        (out/tag/'core-failures.json').write_text(json.dumps(issues,indent=2),encoding='utf-8')
        raw_core[tag]=issues
        core[tag]={name:{'Message':value['Message'],'ProjectStack':project_stack(value['StackTrace'])} for name,value in issues.items()}
        counts[tag]={'corePassed':len(results)-len(issues),'coreTotal':len(results),'coreFailed':len(issues)}
        if not a.reuse_full_tests:run(root,[sys.executable,str(ROOT/'tools/R19F/capture_python_tests.py'),'--root',str(root),'--out',str(out/tag/'python.json')],out/tag/'python-console.log')
        python[tag]=json.loads((out/tag/'python.json').read_text())
        counts[tag].update(pythonPassed=python[tag]['passed'],pythonTotal=python[tag]['total'],pythonSkipped=len(python[tag]['skips']),pythonFailed=len(python[tag]['failures']))
    comparison={'core':{k:{'sameFailure':core['baseline'].get(k)==core['candidate'].get(k),
                          'sameFullStack':raw_core['baseline'].get(k,{}).get('StackTrace')==raw_core['candidate'].get(k,{}).get('StackTrace')}
                        for k in sorted(core['baseline'].keys()|core['candidate'].keys())},
                'pythonFailures':{k:normalize(python['baseline']['failures'].get(k,''))==normalize(python['candidate']['failures'].get(k,''))
                                  for k in sorted(python['baseline']['failures'].keys()|python['candidate']['failures'].keys())},
                'pythonSkips':{k:python['baseline']['skips'].get(k)==python['candidate']['skips'].get(k)
                               for k in sorted(python['baseline']['skips'].keys()|python['candidate']['skips'].keys())}}
    (out/'failure-comparison.json').write_text(json.dumps(comparison,indent=2),encoding='utf-8')
    assert core['baseline']==core['candidate'],'new/changed core failures: '+str([k for k,v in comparison['core'].items() if not v['sameFailure']])
    assert {k:normalize(v) for k,v in python['baseline']['failures'].items()}=={k:normalize(v) for k,v in python['candidate']['failures'].items()},'changed Python failures'
    assert {k:normalize(v) for k,v in python['baseline']['skips'].items()}=={k:normalize(v) for k,v in python['candidate']['skips'].items()},'changed Python skips'
    run(ROOT,['dotnet','test','tests/BattleCore.Tests','-c','Release','--no-build','--filter','FullyQualifiedName~R19F','--logger','trx;LogFileName=objects.trx','--results-directory',str(out/'objects')],out/'objects.log')
    run(ROOT,[sys.executable,'-m','unittest','discover','-s','tools/R19E'],out/'r19e.log')
    run(ROOT,[sys.executable,'-m','unittest','discover','-s','tools/R19F','-p','test_*.py'],out/'tool-tests.log')
    original=[('f23','component_acceptance.py',[],'ComponentReplay','core-execution.json'),
              ('f25','component_acceptance.py',['--static-creator-presentation'],'ComponentReplay','core-execution.json'),
              ('f26','winner_outro_acceptance.py',[],'WinnerOutroReplay','winner-outro-core-receipt.json'),
              ('f29','winner_outro_acceptance.py',['--round-end'],'WinnerOutroReplay','winner-outro-core-receipt.json'),
              ('f30','winner_outro_acceptance.py',['--branch-selector'],'WinnerSelectorReplay','winner-selector-core-receipt.json'),
              ('f31','winner_outro_acceptance.py',['--root-animation'],'WinnerRootReplay','winner-root-core-receipt.json'),
              ('f32','winner_outro_acceptance.py',['--terminal-root'],'WinnerRootReplay','winner-root-core-receipt.json'),
              ('f33','winner_outro_acceptance.py',['--wait-helper'],'WinnerRootReplay','winner-root-core-receipt.json')]
    regressions={}
    for label,script,flags,project,receipt in original:
        receipts=[]
        for tag,root in [('baseline',baseline),('candidate',ROOT)]:
            folder=out/tag/label
            run(root,[sys.executable,'tools/R19F/'+script,*flags,'--out',str(folder)],out/tag/(label+'-generate.log'))
            run(root,['dotnet','run','--project','tools/R19F/'+project,'-c','Release','--',str(folder/'generated')],out/tag/(label+'-core.log'))
            receipts.append(json.loads((folder/'generated'/receipt).read_text()))
        assert receipts[0]==receipts[1],label+' original runtime receipt changed'
        regressions[label]={'cases':len(receipts[1]['cases']),'restoredFrames':sum(c.get('exactRestoredFrames',c.get('exact',0)) for c in receipts[1]['cases'])}
    run(ROOT,[sys.executable,'tools/R19F/exact_zip_regression.py','--reference',str(out/'baseline'),'--out',str(out/'exact-zips')],out/'exact-zips.log')
    for tag,root in [('baseline',baseline),('candidate',ROOT)]:
        folder=out/tag/'f27'
        run(root,[sys.executable,'tools/R19F/act_selection_acceptance.py','--out',str(folder)],out/tag/'f27-generate.log')
        run(root,['dotnet','run','--project','tools/R19F/WinnerOutroReplay','-c','Release','--',str(folder/'p1'),str(folder/'p2')],out/tag/'f27-core.log')
        folder=out/tag/'f10'
        run(root,[sys.executable,'tools/R19F/global_chain_acceptance.py','--object-clock','--out',str(folder)],out/tag/'f10.log')
    assert (out/'baseline/f27/p1/winner-outro-core-receipt.json').read_bytes()==(out/'candidate/f27/p1/winner-outro-core-receipt.json').read_bytes()
    def f10_lines(tag):return [s for s in (out/tag/'f10.log').read_text().splitlines() if s.startswith(('seat=','scenario=','12/12','26/26'))]
    assert f10_lines('baseline')==f10_lines('candidate'),'old F10 outcomes changed'
    for label,flags,project,extra in [('f34',['--explods'],'ComponentReplay',['--effects']),
                                      ('f35',[],'RuntimeReplay',[]),('f36',['--phase-exit','--long-outro'],'RuntimeReplay',[]),
                                      ('f38',['--phase-exit','--full-combat'],'RuntimeReplay',['--full-combat']),
                                      ('f39',['--phase-exit','--full-combat','--object-hitdef'],'RuntimeReplay',['--full-combat']),
                                      ('f40',['--phase-exit','--full-combat','--object-hitdef','--root-cmd'],'RuntimeReplay',['--full-combat']),
                                      ('f41',['--phase-exit','--full-combat','--object-hitdef','--root-edge'],'RuntimeReplay',['--full-combat'])]:
        folder=out/label;script='component_acceptance.py' if label=='f34' else 'runtime_acceptance.py'
        run(ROOT,[sys.executable,'tools/R19F/'+script,*flags,'--out',str(folder)],out/(label+'-generate.log'))
        run(ROOT,['dotnet','run','--project','tools/R19F/'+project,'-c','Release','--',str(folder/'generated'),*extra],out/(label+'-core.log'))
    result={'counts':counts,'sameCoreFailures':True,'samePythonFailures':True,'samePythonSkips':True,'regressions':regressions,
            'f27ReceiptEqual':True,'f10OutcomeEqual':True,'objectsPassed':True,'newFullConfiguration':'f41/generated','staticFullConfiguration':'f38/generated'}
    (out/'acceptance-summary.json').write_text(json.dumps(result,indent=2),encoding='utf-8');print(json.dumps(result,indent=2))

if __name__=='__main__':main()
