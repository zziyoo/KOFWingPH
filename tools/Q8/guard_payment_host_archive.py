import argparse,re
from pathlib import Path
from archive import CASES,generate
from test_guard_contact_owner import owner_inputs,owner_domain
from test_public_guard_host import guard_policy
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--ikemen-root',type=Path,required=True);a=p.parse_args()
    for label in CASES:
        f=owner_inputs(label)
        if label=='Slate':
            f['body.cns']='[Data]\nattack=100\ndefence=100\npower=3000\n'+f['body.cns']
            for key,v in (('damage',3),('getpower',7),('givepower',4)):
                f['body.cns']=re.sub(r'(?m)^('+key+r'\s*=\s*\d+),\d+$',lambda m:m[1]+','+str(v),f['body.cns'])
        generate(a.out.resolve()/label,a.ikemen_root.resolve(),label,files=f,scope=owner_domain(),rules=guard_policy(label))
