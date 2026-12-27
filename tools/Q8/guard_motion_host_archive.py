import argparse,re
from pathlib import Path
from archive import CASES,generate
from test_guard_contact_owner import owner_inputs,owner_domain
from test_public_guard_host import guard_policy
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--ikemen-root',type=Path,required=True);p.add_argument('--zero',action='store_true');a=p.parse_args()
    for label in CASES:
        f=owner_inputs(label)
        f['body.cns']=f['body.cns'].replace('guard.velocity=0','guard.velocity='+('-4' if label=='Amber' else '-6')+'\nground.cornerpush.veloff=0')
        if a.zero:
            f['body.cns']=re.sub(r'(?m)^((?:damage|getpower|givepower)\s*=\s*\d+),\d+$',r'\g<1>,0',f['body.cns'])
        generate(a.out.resolve()/label,a.ikemen_root.resolve(),label,files=f,scope=owner_domain(),rules=guard_policy(label))
