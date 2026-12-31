import json, sys
from pathlib import Path
root=Path(sys.argv[1])
def nodes(e):
    yield e
    for arg in e.get('args',[]):yield from nodes(arg)
for i in (2,3,4):
    d=json.loads((root/str(i)/'source-action-bank.json').read_text())
    states={s['state']:s for s in d['states']}
    for n in (120,130,131,140):
        assert n in states,(i,n)
        for controller in states[n]['controllers']:
            assert not any(e['kind']=='unresolved' and 'inguarddist' in e['value'] for e in nodes(controller['condition'])),(i,n)
    print(i,'native guard-distance controllers admitted')
for i in (2,3):
    d=json.loads((root/str(i)/'source-ordered-negative.json').read_text())
    rows=[c['effect'] for p in d['phases'] if p['state']==-2 for c in p['controllers'] if c['effect']['kind']=='guard-throw-mask']
    assert any(r['mask']==',AT' and r['slot']==0 and r['time']['value']=='1' for r in rows),i
    print(i,'native negative guard throw immunity admitted')
