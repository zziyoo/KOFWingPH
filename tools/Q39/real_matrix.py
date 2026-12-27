"""Independent Q38 read-only replay of the actual authorized five-ZIP cohort.
Do not replace the historical E20 compiler verifier with this audit.
Only fixed labels, counts, state IDs and digests are emitted.
"""
from collections import Counter
from pathlib import Path
import argparse,csv,hashlib,io,json,subprocess,sys,re
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools/R19E'),str(ROOT/'tools/MugenImporter')]
import batch_blocker_matrix as old
from mugen_importer.common_states import FILE,PIN,ENGINE
from mugen_importer.combat import archive_inputs,compile_character,apply_archive_gaps
from mugen_importer.source_ir import build_ir
BASE='b1ab7c990448828075fb3b2c5811452cb0fffeb9'
Q7='2899adfc1c8d65d650cfbfb76583beedf6853039'
E20='4e3d684e58e17c00830f6599ea54c7892ab9f1e8'
C2='5bc102c386b900cfa2777f630bafb5b89cc414d2'
MODES=old.MODES;PROFILES=old.PROFILES
CANDIDATE_DELTA={'tools/MugenImporter/mugen_importer/common_states.py': '5a72a572b73e8f7b4d8b602ae1d88245f2403dfd1d4c1fe936a2629912c4f1f5', 'tools/MugenImporter/mugen_importer/common_ground_hit.py': '7c951fe50f732ed94d6ee25c60da0441652fd41b3319fa862a2a761005216881'}
def check(v,msg):
    if not v:raise ValueError(msg)
def sha(x):return hashlib.sha256(x).hexdigest()
def ref(repo,rev,p):return subprocess.check_output(['git','-C',str(repo),'show',rev+':'+p])
def checked(repo,path,rev=BASE):
    current=(ROOT/path).read_bytes()
    check(current==ref(repo,rev,path),'unpinned working input')
    return current
def inventory(repo):
    # Entire converter package inventory plus two independent measurement modules.
    paths=subprocess.check_output(['git','-C',str(repo),'ls-tree','-r','--name-only',BASE,'tools/MugenImporter/mugen_importer'],text=True).splitlines()
    paths=[p for p in paths if p.endswith('.py')]
    actual=[p.relative_to(ROOT).as_posix() for p in (ROOT/'tools/MugenImporter/mugen_importer').glob('*.py')]
    check(set(paths)==set(actual),'converter module inventory drift')
    paths+=['tools/R19E/batch_import_audit.py','tools/R19E/coverage_report.py','tools/R19E/batch_blocker_matrix.py']
    digest={}
    for p in sorted(paths):
        if p in CANDIDATE_DELTA:
            current=sha((ROOT/p).read_bytes())
            check(current==CANDIDATE_DELTA[p],'candidate source change')
            digest[p]=current
        else:digest[p]=sha(checked(repo,p))
    return sha(json.dumps(digest,sort_keys=True).encode())
def reference(repo):
    out={}
    for mode,size in MODES.items():
        a=json.loads(ref(repo,E20,f'docs/r19-e20-five-case/{mode}-receipt.json'))
        b=json.loads(ref(repo,C2,f'docs/r19-explicit-animation-restart/{mode}-receipt.json'))
        check(a['compilerSha256']=='9c55ae093221f85ec082b4bc0dcaab2900030176bcc75c432ddcc83b0c5dc588','E20 compiler pin')
        for key in ('manifestSha256','compilerSha256'):a.pop(key);b.pop(key)
        check(a==b,'historical receipts differ')
        rows=a['cases'];check(len(rows)==size and all(x['status']=='compiled' for x in rows),'historical cohort')
        out[mode]={r['caseId']:r for r in rows}
        check(len(out[mode])==size,'duplicate case')
    return out
def policy(repo,label,live):
    p=json.loads(checked(repo,'tests/fixtures/generic-import/policy.json'))
    n=json.loads(checked(repo,'tools/R19D/native-combat-policy.json'));n.pop('note');p.update(n)
    path='tools/'+PROFILES[label]+'.binding.json'
    a=json.loads(ref(repo,C2,path));b=json.loads(checked(repo,path))
    check(dict(a,clips=b['clips'])==b,'nonclip policy drift')
    for q in (a,b):
        for k in ('moves','moveSounds','effects'):q.pop(k,None)
    check(old.config_sha(dict(p,binding=b))==old.Q_POLICIES[label],'Q policy digest')
    return dict(p,binding=b if live else a)
def summary(label,mode,cohort,report,fighter,m):
    p=report['phaseCoverage'];codes=Counter()
    for g in report['gaps']:
        # Fixed taxonomy: existing layer classifier, no raw inputs.
        codes[old.batch.classify(g)[0]]+=1
    # Count all selected local/global blockers, preserving identities only.
    roots=sorted({g['state'] for g in report['gaps'] if type(g.get('state')) is int and g['state']>=0})
    return dict(case=label,mode=mode,cohort=cohort,compileStatus=m['compileStatus'],
        phaseCounts=m['phaseCounts'],phaseIds={k:p[k] for k in old.PHASES if k!='parsed'},
        gaps=m['gapCount'],gapLayers=dict(sorted(codes.items())),blockedPositiveStates=len(roots),
        installedMoves=len(fighter['moves']),commands=len(fighter['commands']),wholeLinked=m['wholeSourceLinked'],
        graphs=m['objectGraphs'],closedGraphs=m['closedObjectGraphs'],linkedGraphs=m['finalLinkedObjectGraphs'],
        commonSelected=len(report.get('nativeCommon',{}).get('selected',[])),
        localProducts=sorted(map(int,report.get('localObjectStateProducts',{}))),
        receiptSha=old.config_sha(m))
def run(repo,archives,engine,out):
    compiler=inventory(repo);refs=reference(repo)
    paths={old.batch.digest(p):p for p in archives.glob('*.zip')}
    check(set(paths)=={r['archiveSha256'] for r in refs['standard'].values()} and len(paths)==5,'archive set')
    q7=json.loads(ref(repo,Q7,'docs/integration-q7/matrix.json'))
    historical=ref(repo,BASE,'docs/r19-batch-blocker-matrix/matrix.csv').replace(b'\r\n',b'\n')
    baseline={(r['caseId'],r['mode']):r for r in csv.DictReader(historical.decode('ascii').splitlines())}
    rows=[];product_rows=[];packages={}
    for label in PROFILES:
        pin=refs['standard'][label];p=paths[pin['archiveSha256']]
        members=old.verify_zip(p,label,pin)
        # Separate both ZIP-only and the independently authorized common/palette opt-in.
        for cohort in ('zip-only','q7-opt-in'):
            options={}
            if cohort=='q7-opt-in':
                if label=='Terry98':options['act_request']='def-default'
                elif label in ('KyoOrochiType','Krizalid'):options['ikemen_root']=engine
            if cohort=='q7-opt-in' and not options:
                # Explicit opt-in cohort shares exactly the already compiled identical input.
                for r in [r for r in rows if r['case']==label]:product_rows.append({**r,'cohort':cohort})
                continue
            s,a,missing,v=archive_inputs(p,**options);ir=build_ir(s,a)
            check(v['zipSha256']==pin['archiveSha256'] and v['definitionSha256']==pin['definitionSha256'],'source pin')
            if cohort=='zip-only':
                packages[label]=dict(sha256=pin['archiveSha256'],members=members,parsedState0=sum(x['number']==0 for x in ir['states']),
                    globalControllerCounts={str(n):sum(len(x['controllers']) for x in ir['states'] if x['number']==n) for n in (-3,-2,-1)},
                    sourceVersion='mugen1.0' if ir['sourceInfo'].get('mugenversion')=='1.0' else 'other-or-absent',
                    archiveMissing=[g['field'] for g in missing])
            for mode in MODES:
                if label not in refs[mode]:continue
                refrow=refs[mode][label];domain=old.domain_for(mode)
                check(old.config_sha(domain)==refrow['sourceDomainSha256'],'domain drift')
                live=policy(repo,label,True);historical_policy=policy(repo,label,False)
                check(old.config_sha(historical_policy)==refrow['policySha256'],'E20 policy drift')
                f,b,r=compile_character(s,a,live,label,label.lower(),source_domain=domain)
                apply_archive_gaps(f,b,r,missing);m=old.batch.measure(r)
                result=summary(label,mode,cohort,r,f,m)
                check(not result['wholeLinked'] and not result['installedMoves'] and not result['commands'] and
                      not f.get('sourceNeutral') and not r.get('sourceObjectPlan') and
                      not any(r['phaseCoverage']['finalLinked'].values()),'unexpected promotion needs review')
                if cohort=='zip-only':
                    original=old.project(mode,label,members,ir,missing,f,r,m)
                    result['matchesFrozenRow']={k:str(v) for k,v in original.items()}==baseline[label,mode]
                    result['matchesHistoricalMeasurement']=all(refrow[k]==v for k,v in m.items())
                    rows.append(result)
                else:
                    result['matchesQ7GapCount']=m['gapCount']==q7['packages'][label]['gaps'][mode]
                    result['matchesQ7PhaseCounts']=all(m['phaseCounts'][k]==v for k,v in q7['packages'][label]['phases'].items())
                    product_rows.append(result)
                print(label,cohort,mode,result['gaps'],result['phaseCounts']['locallyGenerated'],flush=True)
    check(len(rows)==len(product_rows)==14,'incomplete replay')
    for r in product_rows:
        r.pop('matchesFrozenRow',None);r.pop('matchesHistoricalMeasurement',None)
        r.setdefault('matchesQ7GapCount',r['gaps']==q7['packages'][r['case']]['gaps'][r['mode']])
        r.setdefault('matchesQ7PhaseCounts',all(r['phaseCounts'][k]==v for k,v in q7['packages'][r['case']]['phases'].items()))
    for rr in (rows,product_rows):rr.sort(key=lambda r:(list(MODES).index(r['mode']),list(PROFILES).index(r['case'])))
    receipt=dict(base=BASE,compilerInventorySha256=compiler,engine=ENGINE,archiveCohort=packages,
        zipRows=rows,optInRows=product_rows,wholeLinked=sum(r['wholeLinked'] for r in rows),
        zipMatches=sum(r['matchesFrozenRow'] for r in rows),historicalMatches=sum(r['matchesHistoricalMeasurement'] for r in rows),
        q7GapMatches=sum(r['matchesQ7GapCount'] for r in product_rows),q7PhaseMatches=sum(r['matchesQ7PhaseCounts'] for r in product_rows))
    with out.open('x',encoding='ascii') as fp:json.dump(receipt,fp,sort_keys=True,indent=2);fp.write('\n')
    print('verified',receipt['zipMatches'],receipt['historicalMatches'],receipt['q7GapMatches'],receipt['q7PhaseMatches'])
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--git-repo',type=Path,required=True);p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args()
    try:run(a.git_repo,a.archives,a.engine,a.out)
    except Exception as exc:
        # Never print an arbitrary exception from the private input.
        p.exit(1,'Audit failed: '+type(exc).__name__+' (inspect locally).\n')
