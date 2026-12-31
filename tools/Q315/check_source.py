import json
import sys
from pathlib import Path
root = Path(sys.argv[1])
for seat in (2, 3, 4):
    data = json.loads((root / str(seat) / 'source-action-bank.json').read_text())
    states = {s['state']: s for s in data['states']}
    absent = set((150, 151, 152, 153, 5000, 5001, 5010, 5011)) - states.keys()
    assert not absent, (seat, absent)
    for number in (5000, 5001, 5010, 5011):
        barriers = [s['kind'] for s in states[number]['controllers'] if s['barrier']]
        expected = ['explod'] if seat == 4 and number in (5001, 5011) else []
        assert barriers == expected, (seat, number, barriers)
    print(seat, 'ground reaction bodies imported')
