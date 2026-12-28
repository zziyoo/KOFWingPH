"""Read the additional standing normal and its source-owned positive body."""
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]/"MugenImporter"))
sys.path.insert(0, str(Path(__file__).resolve().parents[1]/'Q69'))
from owned_normal import _controller, compile_normal, require


def compile_near(ir):
    base = compile_normal(ir)
    row, = [s for s in ir['states'] if s['number'] == 205]
    header = dict(row['entries'])
    require(len(header) == len(row['entries']) and header == {**base['header'], 'juggle':'8', 'velset':'0,0'}
            and ir['sourceFiles'][row['file']] == base['ownerSha256'], 'near attack header or owner')
    controllers = [_controller(c) for c in row['controllers']]
    require([c['kind'] for c in controllers] == [c['kind'] for c in base['controllers']] and
            [c['line'] for c in controllers] == sorted(set(c['line'] for c in controllers)) and
            all(c['file'] == row['file'] and c['line'] > row['line'] for c in row['controllers']),
            'near normal schedule')
    return dict(state=row['number'], line=row['line'], header=header, controllers=controllers,
                ownerSha256=base['ownerSha256'], guardDistance=base['guardDistance'], animations=base['animations'])
