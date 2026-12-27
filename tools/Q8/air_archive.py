import argparse
from pathlib import Path
from archive import CASES,generate
from test_common_air import air_domain,air_inputs
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--ikemen-root',type=Path,required=True);a=p.parse_args()
    for label in CASES:generate(a.out.resolve()/label,a.ikemen_root.resolve(),label,files=air_inputs(label),scope=air_domain())
