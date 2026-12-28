"""Private identity-only source product for proved finite helper ID operands.

No controller firing, helper body lowering or public character linkage.
The exact authorized archive provides the source; never publish the product.
"""
import argparse,json,re
from pathlib import Path
from hashlib import sha256
from collections import Counter
from mugen_importer.combat import archive_inputs
from mugen_importer.expressions import parse_expression
from mugen_importer.source_ir import build_ir,select_archive_positive_states
from mugen_importer.finite_dependencies import prove_own_integer_slot,finite_ints

ARCHIVE='1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390'
PINS={'src/bytecode.go':'919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8',
      'src/char.go':'57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed'}
def require(ok,label):
    if not ok:raise ValueError(label)
def encode(v):return json.dumps(v,sort_keys=True,ensure_ascii=False,separators=(',',':')).encode('utf8')

def generate(archives,engine):
    for name,digest in PINS.items():
        p=engine/name;require(p.is_file() and sha256(p.read_bytes()).hexdigest()==digest,'native identity source pin')
    paths=[p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==ARCHIVE]
    require(len(paths)==1,'exact owner archive required')
    s,a,g,prov=archive_inputs(paths[0]);require(not g and prov['dependencies'].get('stcommon') in s,'whole own writer corpus')
    raw=build_ir(s,a);ir,_=select_archive_positive_states(raw)
    proof=prove_own_integer_slot(raw,27)
    require(proof is not None and len(proof['values'])==5 and proof['writes']==5,'own slot invariant')
    definitions=Counter(st['number'] for st in ir['states']);sites=[]
    for state in ir['states']:
        for ordinal,c in enumerate(state['controllers']):
            if c['type']!='helper':continue
            row=dict(c['entries']);ident=row.get('id','0')
            if re.fullmatch(r'[+-]?\d+',ident.strip()):continue
            params=[(k,v) for k,v in c['entries'] if not k.startswith('trigger')]
            require(len(dict(params))==len(params),'ambiguous helper parameters')
            require('redirectid' not in row and row.get('helpertype','normal').lower()=='normal','unsupported creator owner')
            target=row.get('stateno','0')
            require(re.fullmatch(r'\d+',target) is not None and definitions[int(target)]==1,'unavailable own target body')
            expr=parse_expression(ident)
            def safe(node):
                if node.kind=='number':return re.fullmatch(r'\d+',node.value) is not None
                if node.kind=='call':return node.value=='var' and len(node.args)==1 and node.args[0].kind=='number' and node.args[0].value=='27'
                return node.kind=='binary' and node.value=='+' and len(node.args)==2 and all(map(safe,node.args))
            require(safe(expr),'unsupported identity AST')
            candidates=finite_ints(expr,{27:proof['values']})
            require(candidates is not None and len(candidates)==5 and min(candidates)>=0,'unproved finite ID')
            # This hash binds the exact creator/controller site without
            # publishing its trigger body or source archive.
            site_hash=sha256(encode([state['file'],state['number'],state['line'],ordinal,c['entries']])).hexdigest()
            sites.append(dict(index=len(sites),creatorState=state['number'],targetState=int(target),siteHash=site_hash,
                selector=expr.document(),candidates=candidates,triggerSha256=sha256(encode([(k,v) for k,v in c['entries'] if k.startswith('trigger')])).hexdigest(),
                triggerAstAvailable=c['condition'] is not None,
                keyctrl=int(row.get('keyctrl','0'))))
    require(len(sites)==14,'actual owner dynamic site inventory')
    return encode(dict(format=1,archiveSha256=ARCHIVE,definitionSha256=prov['definitionSha256'],
        sourceInventorySha256=sha256(encode(raw['sourceFiles'])).hexdigest(),nativeSources=PINS,
        bank=proof,sites=sites,triggerExecutionProven=False,finalLinked=False))

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args()
    b=generate(a.archives,a.engine);a.out.write_bytes(b);print('private selector product',len(b),sha256(b).hexdigest())
