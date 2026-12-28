"""Real five-archive dependency ranges, aggregate-only publishable receipt."""
import argparse, hashlib, json, re
from pathlib import Path
from collections import Counter
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir, select_archive_positive_states
from mugen_importer.finite_dependencies import audit_state_targets, prove_own_integer_slot
from mugen_importer.expressions import parse_expression, evaluate

PACKS={
    'Terry98':'299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698',
    'CloneZero2000':'1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4',
    'Rugal2002':'1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390',
    'KyoOrochiType':'f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb',
    'Krizalid':'f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2',
}
PINS={'src/bytecode.go':'919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8',
      'src/char.go':'57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed'}
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def check(ok,what):
    if not ok:raise ValueError(what)
def run(archives,engine):
    for path,digest in PINS.items():check(sha(engine/path)==digest,'native semantics pin')
    files={sha(p):p for p in archives.glob('*.zip')}
    check(set(files)==set(PACKS.values()),'five package pins')
    out={}
    for label,sha256 in PACKS.items():
        source,air,gaps,prov=archive_inputs(files[sha256])
        raw=build_ir(source,air);ir,_=select_archive_positive_states(raw)
        # All owned archives only; never infer the variable bank invariant
        # for owners whose supplied common body is missing/external.
        own=not gaps and prov['dependencies'].get('stcommon') in source
        proofs=[x for i in range(60) if (x:=prove_own_integer_slot(raw,i))] if own else []
        bank={x['slot']:x['values'] for x in proofs}
        plain=[r for r in audit_state_targets(ir)['rows'] if r['dynamic']]
        wide=[r for r in audit_state_targets(ir,bank)['rows'] if r['dynamic']]
        check(len(plain)==len(wide),'range analysis dropped sites')
        bounded=lambda rs:[r for r in rs if r['rangeStatus']=='bounded']
        check(all(not r['runtimeLinked'] for r in wide),'unexpected runtime claim')
        check(all(a['rangeStatus']!='bounded' or set(a['candidates'])<=set(b['candidates']) for a,b in zip(plain,wide)),'bounded range weakened')
        # Local references prove only that numbers exist, not executable closure.
        owned_targets=[r for r in bounded(wide) if r['ownerDomain'] in ('executing-owner','actor-own')]
        complete=[r for r in owned_targets if not r['ambiguousHere'] and not r['missingHere'] and r['resolvedHere']]
        summary=dict(dynamicSites=len(plain),boundedWithoutBank=len(bounded(plain)),boundedWithOwnBank=len(bounded(wide)),
            provenFreshOwnSlots=len(proofs),localBoundedStateSites=len(owned_targets),localCandidatesPresent=len(complete),
            remainingByField={k:n for k,n in sorted(Counter(r['controller']+'.'+r['field'] for r in wide if r['rangeStatus']!='bounded').items())})
        if label=='Rugal2002':
            proof=next(x for x in proofs if x['slot']==27)
            check(len(proof['values'])==5 and proof['writes']==5,'owned writer proof')
            lookup={(c['file'],c['line']):dict(c['entries']) for s in ir['states'] for c in s['controllers']}
            ids=[r for r in wide if r['controller']=='helper' and r['field']=='id']
            check(len(ids)==14 and all(r['rangeStatus']=='bounded' for r in ids),'dynamic helper ranges')
            evaluations=0
            for r in ids:
                # Independent enumeration of the actual source expression
                # over the proved fresh-own slot invariant; no executable helper
                # or creator/lookup binding is implied.
                raw_expr=lookup[r['file'],r['line']]['id']
                expected=set()
                for value in proof['values']:
                    actual=evaluate(parse_expression(raw_expr),{'var(27)':value})
                    # Independent literal-offset expectation, not the abstract
                    # interpreter used by the range pass.
                    norm=re.sub(r'\s+','',raw_expr.lower())
                    match=re.fullmatch(r'(\d+)\+var\(27\)|var\(27\)\+(\d+)|var\(27\)',norm)
                    check(match is not None,'unsupported actual ID expression')
                    target=value+int(match.group(1) or match.group(2) or '0')
                    check(actual==target,'source ID evaluation');expected.add(target);evaluations+=1
                check(expected==set(r['candidates']),'ID range mismatch')
            summary['helperIdAudit']=dict(sites=len(ids),slotValues=len(proof['values']),writerSites=proof['writes'],evaluations=evaluations)
        out[label]=summary
    return {'format':1,'nativePins':PINS,'archives':PACKS,'packages':out,'finalLinked':0,'runtimeComplete':False}

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    a=p.parse_args()
    result=run(a.archives,a.engine);a.out.write_text(json.dumps(result,indent=2,sort_keys=True)+'\n')
    for label,row in result['packages'].items():print(label,row['dynamicSites'],row['boundedWithoutBank'],row['boundedWithOwnBank'],row['provenFreshOwnSlots'],row['localBoundedStateSites'],row['localCandidatesPresent'])
