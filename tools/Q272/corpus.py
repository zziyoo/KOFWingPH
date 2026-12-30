"""Compile a private corpus closure matrix from authorized ZIPs.

The detailed graph is an upper-bound reference inventory, not an executable
roster or a runtime/witness claim. Never put generated corpus data in Git.
"""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import json
import re
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.air import select_equivalent_air_blocks
from mugen_importer.common_states import CommonSource, content, PIN, FILE, ENGINE
from mugen_importer.source_ir import build_ir
from mugen_importer.sff import read_sff
from mugen_importer.contact_ownership_graph import Bank,canonical,inventory,verify

NATIVE_PINS={**PIN,
    'src/bytecode.go':'919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8',
    'src/compiler_functions.go':'9a970c936abab09906305d6b81017111b52c4b05abca2dc99b7c201bf3604a96',
    'data/common.air':'71307992d9e5d26f05c29ef846dd878de998345ad584f66324cb6cf294e7f177',
}

def check_engine(engine):
    root=engine.resolve()
    for name,digest in sorted(NATIVE_PINS.items()):
        path=root/name
        if not path.resolve().is_relative_to(root) or not path.is_file() or path.stat().st_size>4*1024*1024:
            raise ValueError("unproved engine source member")
        raw=path.read_bytes().replace(b'\r\n',b'\n')
        if sha256(raw).hexdigest()!=digest:
            raise ValueError("engine ownership source mismatch: "+name)
    return dict(commit=ENGINE,files=dict(sorted(NATIVE_PINS.items())))

def load(archive,engine):
    src,air,missing,prov=archive_inputs(archive)
    if missing:
        src,air,missing,prov=archive_inputs(archive,ikemen_root=engine)
    if missing:raise ValueError("unclosed DEF members")
    common=getattr(src,'native_common',None)
    declarations=[]
    if common is not None:
        if not isinstance(common,CommonSource) or common is not getattr(src,'_archive_common',None) or common.archive!=content(src) or common.air!=sha256(air.encode()).hexdigest() or common.info!=tuple(src.source_info.items()):
            raise ValueError("unproved external common source")
        # The native resolver matched the pinned engine file to its digest.
        # Read its declaration inventory only: no claim that ZSS bodies ran.
        native=(engine/FILE).read_bytes().replace(b'\r\n',b'\n')
        if sha256(native).hexdigest()!=PIN[FILE] or native.decode('utf-8-sig')!=common.text:
            raise ValueError("common source mismatch")
        declarations=[int(m[1]) for line in common.text.splitlines() if (m:=re.match(r'^\[StateDef\s+([0-9]+);',line,re.I))]
        if len(declarations)!=53 or len(set(declarations))!=53:raise ValueError("incomplete native declaration inventory")
    # Reuse established equivalent AIR selection only. Missing or divergent
    # duplicates are preserved in the resulting graph as an ambiguity.
    selected_air,_=select_equivalent_air_blocks(air)
    ir=build_ir(src,selected_air)
    sprites=[(s.group,s.image) for s in read_sff(src.sprite_source[1])]
    return Bank(prov['zipSha256'],ir,sprites,declarations)

def build(archives,engine):
    engine_identity=check_engine(engine)
    banks={}
    for p in sorted(archives.glob('*.zip')):
        b=load(p,engine)
        if b.archive in banks:raise ValueError("duplicate source archive")
        banks[b.archive]=b
    if len(banks)<2:raise ValueError("at least two distinct source banks required")
    pairs=[]
    for i,a in sorted(banks.items()):
        for j,b in sorted(banks.items()):
            pairs.append(inventory(a,b))
    return dict(schema='corpus-contact-ownership-v1',engine=engine_identity,
        banks=[b.summary() for _,b in sorted(banks.items())],pairs=pairs,
        runtimeComplete=False,wholeRolesCertified=0)

def summary(report):
    per_bank=[]
    for bank in report['banks']:
        key=bank['identity']['archive']
        pairs=[p for p in report['pairs'] if p['issuer']==key]
        statuses=Counter(r['referenceStatus'] for p in pairs for r in p['routes'])
        dispatch=Counter((r['dispatch']['controller'],r['dispatch']['field']) for r in pairs[0]['routes'])
        issues=Counter(i['kind'] for p in pairs for r in p['routes'] for i in r['issues'])
        borrowed=Counter()
        for p in pairs:
            for r in p['routes']:borrowed.update(r['controllerRequirements'])
        per_bank.append(dict(archive=key,states=bank['declaredStates'],
            controllers=sum(bank['controllers'].values()),globals=sum(bank['globalControllers'].values()),
            parseIssues=bank['parseIssues'],airDiagnostics=bank['airDiagnostics'],actions=bank['actions'],
            missingOwnSpriteUses=bank['missingOwnSpriteUses'],sourceTransferSites=sum(dispatch.values()),
            bySite=[dict(controller=k[0],field=k[1],count=n) for k,n in sorted(dispatch.items())],
            pairReferenceCandidates=dict(sorted(statuses.items())),referenceIssues=dict(sorted(issues.items())),
            borrowedControllerRequirements=dict(sorted(borrowed.items())),runtimeComplete=False))
    return dict(schema='corpus-contact-ownership-summary-v1',engine=report['engine'],sources=len(report['banks']),
        orderedPairs=len(report['pairs']),banks=per_bank,wholeRolesCertified=0,
        runtimeComplete=False)

def main():
    p=ArgumentParser(description=__doc__)
    p.add_argument('--archives',type=Path,required=True)
    p.add_argument('--engine',type=Path,required=True)
    p.add_argument('--output',type=Path,required=True)
    p.add_argument('--verify',action='store_true')
    a=p.parse_args()
    out=a.output.resolve()
    if out.is_relative_to(ROOT):p.error('private output must remain outside the repository')
    report=build(a.archives.resolve(),a.engine.resolve())
    detailed=canonical(report)
    overview=canonical(summary(report))
    if a.verify:
        if detailed!=(out/'graph.json').read_bytes() or overview!=(out/'summary.json').read_bytes():
            raise ValueError("corpus receipt differs from original source recomputation")
    else:
        out.mkdir(mode=0o700)
        (out/'graph.json').write_bytes(detailed)
        (out/'summary.json').write_bytes(overview)
    print('sources',len(report['banks']),'pairs',len(report['pairs']),
        'sites',sum(b['sourceTransferSites'] for b in summary(report)['banks']),
        'pair candidates',sum(len(p['routes']) for p in report['pairs']),
        'graph sha256',sha256(detailed).hexdigest(),'summary sha256',sha256(overview).hexdigest())

if __name__=='__main__':main()
