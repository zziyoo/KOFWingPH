import argparse,json
from pathlib import Path
from archive import CASES
from test_common_backdash import product,backdash_inputs
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);a=p.parse_args()
    a.out.mkdir(parents=True,exist_ok=False)
    for label in CASES:
        for variant in (False,True):
            name=label+('Variant' if variant else '')
            (a.out/(name+'.json')).write_text(json.dumps(product(backdash_inputs(label,variant)),indent=2)+'\n')
