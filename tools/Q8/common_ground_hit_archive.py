import argparse,json
from pathlib import Path
from archive import CASES
from test_common_ground_hit import product,ground_inputs
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);a=p.parse_args();a.out.mkdir(parents=True,exist_ok=False)
    for label in CASES:(a.out/(label+'.json')).write_text(json.dumps(product(ground_inputs(label)),indent=2)+'\n')
