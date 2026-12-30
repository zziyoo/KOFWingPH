"""Generate the exact uninstrumented public owner-clock source for the Core CLI."""
import argparse
import json
from pathlib import Path
import sys

from reference_owner_counts import FIXTURE, source

sys.path.insert(0, str(FIXTURE.parents[3] / 'tools/MugenImporter'))
from mugen_importer.projectile_interactions import KEY, source_digest


def policy(text, air):
    value = json.loads((FIXTURE / 'policy.json').read_text(encoding='utf8'))
    spec = value[KEY]
    spec['reviewedSourceSha256'] = source_digest({'shot.cns': text}, air)
    entry, = spec['projectiles']
    entry.update(countSource='ikemenP1Active', removalSource='ikemenFinite')
    entry['interaction']['freezeDuringSuperPause'] = True
    return value


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('path', choices=('hit', 'last', 'block', 'cancel', 'expire', 'edge', 'edgeRepeat'))
    cli.add_argument('gate', choices=('id', 'all'))
    cli.add_argument('out', type=Path)
    args = cli.parse_args()
    text, air = source(args.path, args.gate)
    args.out.mkdir()
    for name, body in [('shot.cns', text), ('shot.air', air), ('policy.json', json.dumps(policy(text, air)))]:
        (args.out / name).write_text(body, encoding='utf8')
