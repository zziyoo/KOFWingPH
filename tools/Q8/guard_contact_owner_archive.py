import argparse
from pathlib import Path
from archive import CASES,generate
from test_guard_contact_owner import owner_inputs,owner_domain
from test_public_guard_host import guard_policy
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--ikemen-root',type=Path,required=True);a=p.parse_args()
    for label in CASES:generate(a.out.resolve()/label,a.ikemen_root.resolve(),label,files=owner_inputs(label),scope=owner_domain(),rules=guard_policy(label))
