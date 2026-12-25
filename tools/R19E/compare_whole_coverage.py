"""Compare legacy and registered whole-character output on EXACTLY the same source and policy.

Use repository-owned data by default. --archive/--def-file is optional; the ZIP
is never extracted, copied or written to the report. No runtime acceptance is
inferred from the existence of a generated file.
"""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
from coverage_report import ROOT, classify
from mugen_importer.combat import apply_archive_gaps, archive_inputs, compile_character
from mugen_importer.source_ir import build_ir

FIX=ROOT/'tests/fixtures/whole-import'


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def counts(report):
    phases=report.get('phaseCoverage',{})
    components=report.get('objectComponents',{})
    graphs=components.get('components',[])
    for role in ('root', 'object'):
        closed = set(phases.get('dependencyClosed', {}).get(role, ()))
        linked = set(phases.get('finalLinked', {}).get(role, ()))
        if not linked <= closed:
            raise ValueError(f'linked {role} is not dependency closed')
        for field in ('coreVerified', 'windowsVerified'):
            if not set(phases.get(field, {}).get(role, ())) <= linked:
                raise ValueError(f'{field} {role} lacks final linkage')
    linked_objects = set(phases.get('finalLinked', {}).get('object', ()))
    for graph in graphs:
        if graph['finalLinked'] and (not graph['dependencyClosed'] or
                not set(graph['states']) <= linked_objects or
                any(graph.get(k) for k in ('archiveBlocked', 'unloweredCreationSites',
                    'blockedCreatorOwners', 'incompletePrograms', 'missingActions', 'motionGaps',
                    'incompleteSpriteReferences'))):
            raise ValueError('incomplete object graph cannot be final linked')
    graph_closed=[graph for graph in graphs if graph['dependencyClosed']]
    animations=components.get('animations', {})
    # Indexed source references are not decoded pages, and neither operation
    # proves that an engine rendered a frame. Read only the separate receipt.
    receipt = report.get('resourceDelivery')
    delivered = 0
    if receipt is not None:
        if report.get('gaps') or not report.get('sourceObjectPlan') or not receipt.get('sourceSffSha256'):
            raise ValueError('resource receipt without a closed source plan')
        if not report.get('zipSha256') or receipt.get('sourceArchiveSha256') != report['zipSha256']:
            raise ValueError('resource receipt belongs to a different or unknown source archive')
        pages=receipt['decodedPages']
        if type(pages) is not int or pages < 0 or len(receipt['pageSha256']) != pages:
            raise ValueError('incomplete decoded atlas receipt')
        covered=set(receipt['actions'])
        for graph in graphs:
            if graph['finalLinked']:
                if not set(graph['animations']) <= covered:
                    raise ValueError('incomplete decoded action coverage')
                if any(not f['blank'] for a in graph['animations'] for f in animations[str(a)]['frames']):
                    if not pages:
                        raise ValueError('visible object frames lack a decoded atlas')
                    delivered += 1
    air=list(animations.values())
    reference_frames=[f for action in air for f in action['frames'] if not f['blank']]
    state_counts={field:{role:len(phases[field][role]) for role in ('root','object')}
                  for field in ('parsed','localSemantics','locallyGenerated','dependencyClosed',
                                'finalLinked','coreVerified','windowsVerified','blockedUpstream')}
    return {'stateCounts':state_counts,
            'localObjectPrograms':len(phases.get('locallyGenerated',{}).get('object',[])),
            'closedObjectStates':len({n for graph in graph_closed for n in graph['states']}),
            'resourceDeliveredGraphs':delivered,
            'decodedAtlasPages':receipt['decodedPages'] if receipt is not None else None,
            'runtimeLoadedAtlasPages':receipt.get('runtimeLoadedPages') if receipt and receipt.get('runtimeVerified') else None,
            'objectGraphs':len(graphs),'closedObjectGraphs':len(graph_closed),
            'authoredSpriteReferences':len(reference_frames),
            'resolvedSpriteReferences':sum(frame['spriteIndex'] is not None for frame in reference_frames),
            'completeAirActions':sum(action['referencesComplete'] for action in air),
            'finalLinkedObjectStates':len(phases.get('finalLinked',{}).get('object',[])),
            'finalLinkedRootStates':len(phases.get('finalLinked',{}).get('root',[])),
            'isolatedConfigurationGenerated':bool(report.get('sourceObjectPlan')),
            'coreObjectStatesVerified':len(phases.get('coreVerified',{}).get('object',[])),
            'formalCharacterAccepted':report.get('releaseAccepted',False),
            'upstreamBlockedObjectStates':len(phases.get('blockedUpstream',{}).get('object',[])),
            'creatorBlockedGraphStates':len({n for c in graphs if c['unloweredCreationSites'] or
                                             c['blockedCreatorOwners'] or c.get('archiveBlocked') for n in c['states']}),
            'independentlyBlockedObjectStates':len({gap['objectState'] for gap in report['gaps'] if 'objectState' in gap})}


def compact(report, parsed):
    categories=Counter()
    for gap in report['gaps']:
        layer,_=classify(gap)
        if gap.get('field') in ('dependency','entry','variable','link'):
            layer='unclosedDependencies'
        categories[layer]+=1
    legacy='coverage' not in report
    gen=sorted({r['state'] for r in report['convertedStates']})
    cov=report.get('coverage',{'parsed':parsed,'generated':gen,'dependencyClosed':None,
                               'coreVerified':[],'windowsVerified':[]})
    return {'status':report['status'],'coverage':cov,
            **({'objectCounts':counts(report)} if 'objectComponents' in report else {}),
            **({'phaseCoverage':report['phaseCoverage']} if 'phaseCoverage' in report else {}),
            **({'objectProofs':{
                'stateProducts':[{'state':v['state'],'kind':v['kind'],'incomingObjectStates':v['incomingObjectStates'],
                                  'source':v['site'],'animation':v['program']['animation'],'controllerCount':len(v['program']['controllers']),
                                  'sha256':hashlib.sha256(json.dumps(v,sort_keys=True,separators=(',',':')).encode()).hexdigest()}
                                 for v in report.get('localObjectStateProducts',{}).values()],
                'controllerInventory':{state:dict(sorted(Counter((c['role']+' / '+c['kind']) for c in cs).items()))
                                       for state,cs in report.get('objectProgramInventory',{}).items()},
                'clockedCreators':[{key:node[key] for key in ('sourceId','targetState','site','pauseClock')}
                                   for node in report['objectGraph']['nodes'] if 'pauseClock' in node],
                'independentFailures':[{key:gap[key] for key in ('objectState','stage','file','line','fieldLine','field','reason') if key in gap}
                                       for gap in report['gaps'] if 'objectState' in gap],
            }} if 'objectGraph' in report else {}),
            **({'objectComponents':report['objectComponents']} if 'objectComponents' in report else {}),
            'installedInFighter':gen,'explicitGapCount':len(report['gaps']),
            'gapOccurrencesByLayer':dict(sorted(categories.items())),
            'notes':'Legacy did not certify dependency closure.' if legacy else 'Generation and linkage are not runtime receipts.'}


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--count-report', type=Path,
                   help='summarize a unified import-report.json, including separate source/link/decode receipts')
    p.add_argument('--archive',type=Path);p.add_argument('--def-file');p.add_argument('--policy',type=Path)
    p.add_argument('--source-domain',type=Path,default=FIX/'domain.json')
    p.add_argument('--continuous-objects',action='store_true',help='opt the unified entry into the v2 source-object domain, preserving the complete DEF and compilation policy')
    p.add_argument('--local-object-products',type=Path,help='fresh private directory for non-playable typed object-state programs (never a fighter/sidecar)')
    p.add_argument('--full-report',type=Path,help='fresh private path for the unified report with full source-derived diagnostics')
    p.add_argument('--output',type=Path,required=True)
    a=p.parse_args()
    if a.output.exists():p.error('choose a new report file')
    if a.count_report:
        if a.archive or a.def_file or a.policy or a.continuous_objects or a.local_object_products or a.full_report:
            p.error('--count-report consumes an existing report, not import inputs')
        report = read(a.count_report)
        if 'phaseCoverage' not in report or 'objectComponents' not in report:
            p.error('--count-report requires a unified source-object report')
        summary = counts(report)
        a.output.parent.mkdir(parents=True, exist_ok=True)
        with a.output.open('x', encoding='utf-8') as out:
            json.dump(summary, out, indent=2)
            out.write('\n')
        return
    if a.full_report and (a.full_report.exists() or a.full_report.resolve()==a.output.resolve()):
        p.error('choose a separate new private full-report file')
    if bool(a.archive)!=bool(a.def_file):p.error('archive and definition must be specified together')
    policy=read(a.policy or ROOT/'tests/fixtures/generic-import/policy.json')
    if a.archive:
        sources,air,missing,provenance=archive_inputs(a.archive,a.def_file)
        if not a.policy:  # match the published fd6f6d7 private-archive baseline policy
            policy['attack']=read(ROOT/'tools/R19D/native-combat-policy.json')
            policy['attack'].pop('note',None)
            policy['binding']=read(ROOT/'tools/MugenImporter/profiles/terry98.binding.json')
    else:
        sources={'owned.cns':(FIX/'owned.cns').read_text(encoding='utf-8')}
        air=(FIX/'owned.air').read_text(encoding='utf-8')
        provenance={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in (FIX/'owned.cns',FIX/'owned.air')}
        missing=[]
    domain=read(a.source_domain)
    if a.continuous_objects:domain['sourceObjects']={**domain.get('sourceObjects',{}),'schemaVersion':2}
    parsed=sorted({s['number'] for s in build_ir(sources,air)['states'] if s['number']>=0})
    out={'format':1,'inputFingerprints':provenance,'sameInput':True,'domain':domain,
         'policySha256':hashlib.sha256(json.dumps(policy,sort_keys=True).encode()).hexdigest()}
    for tag,cap in [('legacy',None),('registered',domain)]:
        f,b,r=compile_character(sources,air,policy,'CoverageAudit','coverage-audit',source_domain=cap)
        apply_archive_gaps(f,b,r,missing)
        out[tag]=compact(r,parsed)
        if tag=='registered' and a.full_report:
            a.full_report.parent.mkdir(parents=True,exist_ok=True)
            with a.full_report.open('x',encoding='utf-8') as full:
                json.dump(r,full,ensure_ascii=False,indent=2)
                full.write('\n')
        if tag=='registered' and a.local_object_products:
            a.local_object_products.mkdir(mode=0o700,parents=True,exist_ok=False)
            for state,v in r.get('localObjectStateProducts',{}).items():
                (a.local_object_products/f'local-state-{int(state)}.json').write_text(
                    json.dumps(v,sort_keys=True,separators=(',',':')),encoding='utf-8')
    out['generatedDelta']=len(out['registered']['coverage']['generated'])-len(out['legacy']['coverage']['generated'])
    a.output.parent.mkdir(parents=True,exist_ok=True)
    a.output.write_text(json.dumps(out,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print('legacy generated:',len(out['legacy']['coverage']['generated']),'registered generated:',
          len(out['registered']['coverage']['generated']),'registered closed:',len(out['registered']['installedInFighter']))


if __name__=='__main__':main()
