import argparse
from pathlib import Path
from archive import CASES,generate
from test_authored_jump import jump_policy
from test_posture_entries import posture_domain,posture_inputs,full_posture_inputs
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--ikemen-root',type=Path,required=True);a=p.parse_args()
    for label in CASES:
        generate(a.out.resolve()/label,a.ikemen_root.resolve(),label,files=posture_inputs(label),scope=posture_domain(),rules=jump_policy(label))
        generate(a.out.resolve()/(label+"Full"),a.ikemen_root.resolve(),label,files=full_posture_inputs(label),scope=posture_domain(),rules=jump_policy(label))
