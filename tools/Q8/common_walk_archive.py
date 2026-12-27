import argparse
import json
from pathlib import Path
from archive import CASES
from test_common_walk import walk_inputs,product
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);a=p.parse_args()
    a.out.mkdir(parents=True,exist_ok=False)
    for label in CASES:(a.out/(label+'.json')).write_text(json.dumps(product(walk_inputs(label)),indent=2)+'\n')
