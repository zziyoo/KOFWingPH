import argparse,json
from pathlib import Path
from archive import CASES
from test_common_run import product,run_inputs
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);a=p.parse_args()
    a.out.mkdir(parents=True,exist_ok=False)
    for label in CASES:
        for threshold in (None,7):
            name=label if threshold is None else label+'Threshold'
            (a.out/(name+'.json')).write_text(json.dumps(product(run_inputs(label,threshold)),indent=2)+'\n')
