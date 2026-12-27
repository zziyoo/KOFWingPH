import argparse
from pathlib import Path
from archive import CASES,generate
from test_authored_jump import jump_policy
from test_jump_set import jump_set_domain,jump_set_inputs
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--ikemen-root',type=Path,required=True);a=p.parse_args()
    for label in CASES:
        for count in (2,3,4):
            generate(a.out.resolve()/f'{label}{count}',a.ikemen_root.resolve(),label,files=jump_set_inputs(label,count),scope=jump_set_domain(),rules=jump_policy(label))
