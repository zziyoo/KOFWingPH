"""Private actual root -2 compiler product from the reviewed original opening IR."""
from pathlib import Path
import sys,json,re
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.opening_product import digest,wire,document
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir,select_archive_positive_states
def row(r):
    k=r['kind'];p=dict(r['params']);effect=None
    if k in ('varset','varadd'):
        q={k:v for k,v in p.items() if k not in ('ignorehitpause','supermovetime','pausemovetime')}
        if set(q) in ({'v','value'},{'fv','value'}):
            fl='fv'in q;slot=int(q.get('fv' if fl else 'v'));raw=q['value']
        else:
            assert len(q)==1,(r['site'],q)
            n,raw=next(iter(q.items()));m=re.fullmatch(r'(f?var)\((\d+)\)',n);assert m
            fl=m[1]=='fvar';slot=int(m[2])
        effect=dict(float=fl,slot=slot,value=document(raw))
    elif k=='varrandom':
        lo,hi=map(int,p['range'].split(','));effect=dict(slot=int(p['v']),lo=lo,hi=hi)
    elif k in ('lifeset','powerset','attackmulset','defencemulset'):
        effect=dict(value=document(p['value']))
    elif k in ('helper','explod','removeexplod'):
        effect=dict(id=document(p['id']))
    elif k in ('displaytoclipboard','appendtoclipboard'):
        effect=dict(values=[document(v) for v in p['params'].split(',')])
    elif k in ('null','assertspecial','stopsnd'):
        effect={}
    return {**r,'effect':effect}
def compile(opening,body,archive):
    a=opening.read_bytes();b=body.read_bytes()
    assert digest(a)=='1102cdeafaa905b679f0d5cbd1b0cd7fe703e4a80c40c847a326b037b2d0fc14'
    assert digest(b)=='c2ed5d7b4189afeda31dcac0eb80f1cc4c431af180c45706ae66a66b3e23e3ab'
    x=json.loads(a);q=json.loads(b);r,=[s for s in x['negative'] if s['state']==-2]
    assert len(r['rows'])==193 and [r['rows'][i]for i in (14,15,16,18,19,20)]==q['creators']
    s,air,g,prov=archive_inputs(archive,act_request='1');assert not g and prov['zipSha256']==x['archive']
    ir=build_ir(s,air);selected,_=select_archive_positive_states(ir)
    extras=[]
    for id in (7530,8100):
        extra,=[z for z in selected['states']if z['number']==id]
        header=dict(extra['entries']);assert header['movetype']=='I' and header['type']=='A'
        extras.append(dict(id=id,ownerSha256=ir['sourceFiles'][extra['file']],header=header))
    return wire(dict(format=1,archive=x['archive'],opening=digest(a),body=digest(b),native=x['native'],
        extraCreators=extras,
        rows=[row(z)for z in r['rows']],dependencyClosed=False,finalLinked=False))
if __name__=='__main__':
    opening,body,archive,out=map(Path,sys.argv[1:]);r=compile(opening,body,archive);assert r==compile(opening,body,archive)
    assert not out.exists()and not out.resolve().is_relative_to(ROOT)
    out.write_bytes(r);out.chmod(0o600);print(digest(r))
