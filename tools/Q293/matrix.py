"""Actual multi-role physical first-selection observation matrix."""
from pathlib import Path
import sys,runpy
from hashlib import sha256
M=runpy.run_path(str(Path(__file__).with_name('observe_native.py')))
C=runpy.run_path(str(Path(__file__).with_name('compare_native.py')))
root,products=map(Path,sys.argv[1:3])
failed=[]
for role in (sys.argv[3:] or ['kyo','rugal','zero','kriz','terry']):
    target='rugal' if role=='kyo' else 'kyo'
    cases=[('near-a',40,[16]),('far-a',120,[16]),('near-x',40,[128]),('far-x',120,[128]),
           ('crouch',55,[2]*8+[2|128]),('motion',100,[2,2,10,8,8|16]),('priority',55,[16|128])]
    if role=='terry':cases.append(('direct-special',100,[2,2,10,8|128]))
    for seat in (0,1):
        for name,gap,keys in cases:
            label=f'{role}-{seat}-{name}'
            if seat==1:keys=[(k&~12)|((k&4)<<1)|((k&8)>>1) for k in keys]
            try:
                M['pair'](root,products,role,target,seat,gap,[0]*650+keys+[0]*160,label)
                C['main'](root,products,label)
                print(label,'trace exact',flush=True)
            except Exception as e:
                failed.append(label);print(label,'FAILED',str(e),flush=True)
if failed:raise SystemExit('failed cases: '+', '.join(failed))
