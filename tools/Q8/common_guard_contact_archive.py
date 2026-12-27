import argparse,json
from pathlib import Path
from archive import CASES
from test_common_guard_contact import product,pairs
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);a=p.parse_args();a.out.mkdir(parents=True,exist_ok=False)
    for label,kind,attacker,receiver in pairs():
        (a.out/(label+'-'+kind+'.json')).write_text(json.dumps(product(attacker,receiver,CASES[label][0]),indent=2)+'\n')
