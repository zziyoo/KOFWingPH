"""Read-only local inventory: use the normal whole-character source compiler, export no assets.

The same DEF archive reader may examine palette/SFF metadata as usual. The function does
not render, install, write actor/config files, connect to a service, or print source text.
"""
import argparse, hashlib, json, sys
from collections import Counter
from pathlib import Path
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'MugenImporter'))
from mugen_importer.combat import archive_inputs,apply_archive_gaps,compile_character,decode

def digest(p):
    h=hashlib.sha256()
    with p.open('rb') as f:
        for part in iter(lambda:f.read(1<<20),b''):h.update(part)
    return h.hexdigest()
def run(archive,definition,policy,domain,want,palette):
    paths=[archive,policy,domain];hashes=[digest(p) for p in paths]
    if want and any(y is not None and x.lower()!=y.lower() for x,y in zip(hashes,want)):
        raise ValueError('input fingerprint mismatch; refusing audit')
    src,air,missing,_=archive_inputs(archive,definition,act_request=palette)
    f,b,r=compile_character(src,air,json.loads(decode(policy.read_bytes())),'WinnerAudit','visual',
                            source_domain=json.loads(decode(domain.read_bytes())))
    apply_archive_gaps(f,b,r,missing)
    v=r.get('nativeWinnerFragments',{});rows=v.get('products',[]);pred=v.get('predecessors',[])
    def histogram(it):return dict(sorted(Counter(it).items()))
    summarized=[]
    for e in pred:
        summarized.append({'owner':e['owner']['state'],'sourceLine':e['line'],'base':e['base'],'slot':e['slot'],
            'observedTargets':e['observedTargets'],'candidateTargetsFromRanges':e['candidateTargetsFromRanges'],'sourceRelation':e['sourceRelation'],'exhaustive':e['exhaustive'],'unresolved':e['unresolved'],
            'precedingControllerKinds':[p['kind'] for p in e['throughSite']],
            'otherPotentialWriters':histogram(p['scope']+':'+p['actorRole']+':'+p['kind'] for p in e['otherPotentialWriters'])})
        if 'orderedCommandRandomProgram' in e:
            q=e['orderedCommandRandomProgram']
            if q['status']=='proved-local-only':
                summarized[-1]['orderedPrefix']={'status':q['status'],'sourceLines':[r['controllerLine'] for r in q['rows']],
                    'commandBindingLines':[r['commandSite']['line'] for r in q['rows']],'buttons':[r['button'] for r in q['rows']],
                    'qualifyingCommandMasks':q['closedEffectiveHeldMasks'],'drawsIfNoCommand':q['emptyCommandSetDraws'],
                    'writes':[r['write'] for r in q['rows']],'moduli':[r['modulo'] for r in q['rows']],'residues':[r['equals'] for r in q['rows']],
                    'unmatchedPreservesIncoming':True,'directLaterWriteSites':q['directLaterWriteSites'],'executable':False}
            else:summarized[-1]['orderedPrefix']={'status':'refused','field':q['field']}

    return {'inputSHA256':dict(zip(['archive','policy','sourceDomain'],hashes)),'archiveDependencyGaps':len(missing),
        'counts':v.get('counts',{'locallyGeneratedControllers':0,'distinctSourceStatesWithLocalControllers':0,'wholeStatesGeneratedByFragments':0,'dependencyClosedNativeControllers':0,'linkedNativeControllers':0,
            'coreVerifiedNativeControllers':0,'windowsVerifiedNativeControllers':0}),
        'products':[{'state':p['owner']['state'],'member':Path(p['owner']['file'].replace('\\','/')).name,
            'stateHeaderLine':p['owner']['line'],'controllerLine':p['controllerLine'],**p['program']} for p in rows],
        'refused':len(v.get('rejected',[])),'predecessors':summarized,'semanticSourceHasGaps':bool(r.get('gaps')),
        'wholeCharacterHasGaps':True if r.get('gaps') else None,
        'sourcePlanCandidate':bool(r.get('sourceObjectPlan')), 'assetClosure':'not-checked', 'executableSidecarGenerated':False,
        'notice':'source-only, in memory; no runtime or asset acceptance, no executable output written'}
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--archive',type=Path,required=True);p.add_argument('--def-file',required=True)
    p.add_argument('--policy',type=Path,required=True);p.add_argument('--source-domain',type=Path,required=True)
    p.add_argument('--archive-sha256',required=True);p.add_argument('--policy-sha256');p.add_argument('--domain-sha256')
    p.add_argument('--act-selection',default='def-default');a=p.parse_args()
    print(json.dumps(run(a.archive,a.def_file,a.policy,a.source_domain,[a.archive_sha256,a.policy_sha256,a.domain_sha256],a.act_selection),indent=2))
