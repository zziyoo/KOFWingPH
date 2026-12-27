import argparse
from pathlib import Path
from archive import CASES,generate
from test_public_guard_host import guard_domain,guard_host_inputs,guard_policy
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--ikemen-root',type=Path,required=True);a=p.parse_args()
    for label in CASES:generate(a.out.resolve()/label,a.ikemen_root.resolve(),label,files=guard_host_inputs(label),scope=guard_domain(),rules=guard_policy(label))
