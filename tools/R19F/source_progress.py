"""Recompute source progress and blocker inventory without exporting source or assets.

State heads, successful condition parsing, local products, complete programs and
dependency closure are separate measures. Diagnostic root groups are reproducible
triage units, not a claim that one implementation will resolve each entire group.
"""
import argparse
from collections import Counter,defaultdict
import hashlib
import json
from pathlib import Path
import sys

ROOT=Path(__file__).resolve().parents[2]
CATEGORIES=('parser','expression-controller-semantics','runtime','global-cross-object',
            'state-entry-transition','attack-hit-interaction','animation-resource','unverified-reference')


def collect(ir,report,fingerprints):
    from mugen_importer.source_ir import summarize_gaps
    states=[s for s in ir['states'] if s['number']>=0]
    numbers=Counter(s['number'] for s in states)
    issues={(p['file'],p['line']) for p in ir['parseIssues']}
    parsed={s['number'] for s in states if all((c['file'],c['line']) not in issues and c.get('condition') is not None for c in s['controllers'])}
    # Any rejected duplicate definition withholds a unique, fully parsed owner.
    parsed-={n for n,count in numbers.items() if count>1}
    coverage=report.get('phaseCoverage',{})
    def ids(stage):return sorted({n for role in coverage.get(stage,{}).values() for n in role})
    graphs=report.get('objectComponents',{}).get('components',[])
    gaps=report['gaps'];summary=summarize_gaps(gaps)
    sites={(c['file'],c['line']):(s['number'],c['type']) for s in ir['states'] for c in s['controllers']}
    groups=[];classified=Counter()
    battle={'hitdef','projectile','targetstate','targetbind','hitoverride','hitby','nothitby','reversaldef',
            'hitvelset','hitfallset','hitfallvel','hitfalldamage','targetlifeadd','targetpoweradd'}
    for group in summary['roots']:
        rows=[gaps[i] for i in group['gapIndices']]
        owners={g.get('state',g.get('objectState',sites.get((g.get('file'),g.get('line')),(None,None))[0])) for g in rows}-{None}
        kinds={sites[(g.get('file'),g.get('line'))][1] for g in rows if (g.get('file'),g.get('line')) in sites}
        field=group['field'];category='unverified-reference'
        if any((g.get('file'),g.get('line')) in issues for g in rows):category='parser'
        elif field in ('anim','AIR','ownpal','resourceClosure','sound','sprite','palette'):category='animation-resource'
        elif field in ('global','variable','helper','keyctrl'):category='global-cross-object'
        elif field in ('entry','dependency','stateno','targetStateTransfer'):category='state-entry-transition'
        elif kinds & battle:category='attack-hit-interaction'
        elif field in ('adapter','statedef'):category='runtime'
        elif field in ('trigger','condition','value','controller','flag','capability','type'):category='expression-controller-semantics'
        classified[category]+=1
        global_scope=any(n<0 for n in owners) or field=='global'
        affected=[i for i,g in enumerate(graphs) if global_scope or set(g['states']) & owners or
                  set(g.get('blockedCreatorOwners',[])) & owners]
        groups.append({'id':group['id'],'category':category,'field':field,'occurrences':group['occurrences'],
                       'sourceOwners':sorted(owners),'controllerKinds':sorted(kinds),
                       'potentiallyAffectedObjectGraphs':affected,'globalDependency':global_scope})
    groups.sort(key=lambda g:(-len(g['potentiallyAffectedObjectGraphs']),-len(g['sourceOwners']),-g['occurrences'],g['id']))
    local=set(ids('locallyGenerated'))|set(map(int,report.get('localObjectStateProducts',{})))
    complete=set(report.get('coverage',{}).get('generated',[]))|set(report.get('coverage',{}).get('objectGenerated',[]))
    fragments=report.get('nativeWinnerFragments',{}).get('counts',{})
    linked=not gaps and bool(report.get('installedInFighter')) and report.get('resourceDelivery',{}).get('decodedPages',0)>0
    return {'schemaVersion':1,'inputSHA256':fingerprints,
        'counts':{'sourceStateHeads':len(states),'distinctSourceStates':len(numbers),'conditionParsedUniqueStates':len(parsed),
                  'headerParsedSourceStates':len(numbers),'globalStateHeads':sum(s['number']<0 for s in ir['states']),
                  'localStatePrograms':len(local),'localNativeControllers':fragments.get('locallyGeneratedControllers',0),
                  'completeStatePrograms':len(complete),'dependencyClosedStates':len(ids('dependencyClosed')),
                  'completeObjectGraphs':sum(g['dependencyClosed'] for g in graphs),'objectGraphs':len(graphs),
                  'finalLinkedCharacters':int(linked),'runtimeVerifiedRealCharacters':0,
                  'independentDiagnosticRootGroups':len(groups),'parseIssueSites':len(issues)},
        **({'nativeRoundHostEvidence':report['nativeRoundHostEvidence']} if report.get('nativeRoundHostEvidence') else {}),
        **({'localRangeControllers':report['localRangeControllers']} if report.get('localRangeControllers') else {}),
        'stateSets':{'conditionParsed':sorted(parsed),'localPrograms':sorted(local),'completePrograms':sorted(complete),
                     'dependencyClosed':ids('dependencyClosed')},
        'duplicateStateHeads':{str(n):count for n,count in sorted(numbers.items()) if count>1},
        'blockerCategories':{name:classified[name] for name in CATEGORIES},'blockerGroups':groups,
        'upstreamDiagnosticOccurrences':summary['upstreamConsequences'],
        'runtimeAcceptancePerformed':False,'assetClosure':'blocked-by-source' if gaps else 'not-checked',
        'countingNotes':['Heads include duplicates; distinct source states count each nonnegative ID once.',
            'Condition parsing does not prove controller semantics or typed parameter lowering.',
            'Local native controllers are not counted as complete state programs.',
            'Diagnostic group count and potential graph reach are triage, not measured compatibility gains.',
            'Categories cover current emitted first-failure diagnostics; zero does not prove absence of later blocked mechanisms.',
            'This read-only audit neither creates a runtime character nor performs gameplay acceptance.']}


def compare(before,after):
    if before['inputSHA256']!=after['inputSHA256']:raise ValueError('progress comparison requires identical input fingerprints')
    old={g['id'] for g in before['blockerGroups']};new={g['id'] for g in after['blockerGroups']}
    return {'countDeltas':{k:after['counts'][k]-v for k,v in before['counts'].items()},
            'removedDiagnosticGroups':sorted(old-new),'newDiagnosticGroups':sorted(new-old),
            'newlyDependencyClosedStates':sorted(set(after['stateSets']['dependencyClosed'])-set(before['stateSets']['dependencyClosed']))}


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--archive',type=Path,required=True);p.add_argument('--def-file',required=True)
    p.add_argument('--policy',type=Path,required=True);p.add_argument('--source-domain',type=Path,required=True)
    p.add_argument('--compiler-root',type=Path,default=ROOT);p.add_argument('--baseline',type=Path)
    p.add_argument('--out',type=Path,required=True);a=p.parse_args()
    sys.path.insert(0,str(a.compiler_root.resolve()/'tools/MugenImporter'))
    from mugen_importer.combat import archive_inputs,compile_character,apply_archive_gaps
    from mugen_importer.source_ir import build_ir
    fingerprints={n:hashlib.sha256(path.read_bytes()).hexdigest() for n,path in
                  [('archive',a.archive),('policy',a.policy),('sourceDomain',a.source_domain)]}
    sources,air,missing,provenance=archive_inputs(a.archive,a.def_file,act_request='def-default')
    fingerprints['definition']=provenance['definitionSha256']
    fighter,binding,report=compile_character(sources,air,json.loads(a.policy.read_text(encoding='utf-8-sig')),
        'SourceProgress','source-progress',source_domain=json.loads(a.source_domain.read_text(encoding='utf-8-sig')))
    apply_archive_gaps(fighter,binding,report,missing)
    result=collect(build_ir(sources,air),report,fingerprints)
    if a.baseline:result['comparison']=compare(json.loads(a.baseline.read_text(encoding='utf-8')),result)
    a.out.parent.mkdir(parents=True,exist_ok=True);a.out.write_text(json.dumps(result,indent=2),encoding='utf-8')
    print(json.dumps({'counts':result['counts'],'duplicateStateHeads':result['duplicateStateHeads'],
                      'blockerCategories':result['blockerCategories'],'comparison':result.get('comparison')}))
