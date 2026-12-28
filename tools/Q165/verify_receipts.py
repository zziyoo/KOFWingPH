"""Compare final JSON receipt bytes for the earlier source lanes.
The old and candidate folders are external private artifact directories.
No original package, raw trace or test binary is written into the checkout.
"""
import hashlib
import json
import pathlib
import re
import sys

ROUTES = ("q164", "q163", "q160", "q159", "q158", "q157", "q156",
          "q155", "q154", "q153-expanded", "q153-base", "q147", "default")

def last(path):
    lines=path.read_bytes().splitlines()
    assert lines, path
    value=lines[-1]
    if path.name=="default.log":
        assert re.fullmatch(rb"1920 legacy steps/restores [A-F0-9]{64}",value),path
    else:
        json.loads(value)  # A failed process must not be mistaken for a receipt.
    return value

def main(baseline, candidate):
    rows=[]
    for lane in ROUTES:
        a,b=last(baseline/(lane+".log")),last(candidate/(lane+".log"))
        assert a==b, lane
        rows.append({"route":lane,"matched":True,"sha256":hashlib.sha256(b).hexdigest()})
    print(json.dumps(rows,indent=2))

if __name__=="__main__":
    main(pathlib.Path(sys.argv[1]),pathlib.Path(sys.argv[2]))
