import argparse
from pathlib import Path
from archive import CASES,generate
from test_authored_jump import jump_policy
from test_crouch_return import return_domain,return_inputs
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--ikemen-root',type=Path,required=True);a=p.parse_args()
    for label in CASES:generate(a.out.resolve()/label,a.ikemen_root.resolve(),label,files=return_inputs(label),scope=return_domain(),rules=jump_policy(label))
