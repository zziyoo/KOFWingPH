import argparse
import json
from pathlib import Path
from archive import CASES
from test_common_crouch import crouch_inputs,product
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);a=p.parse_args()
    a.out.mkdir(parents=True,exist_ok=False)
    for label in CASES:
        for guard in (False,True):
            (a.out/(label+('Guard' if guard else '')+'.json')).write_text(json.dumps(product(crouch_inputs(label,guard)),indent=2)+'\n')
