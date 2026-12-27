"""Generate the two independent multi-action original ZIP fixtures."""
import argparse
from pathlib import Path
from archive import CASES, generate
from test_common_root_set import set_domain, set_actions

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--ikemen-root', type=Path, required=True)
    args = parser.parse_args()
    for label in CASES:
        generate(args.out.resolve() / label, args.ikemen_root.resolve(), label,
                 files=set_actions(label), scope=set_domain())
        generate(args.out.resolve() / (label + "Four"), args.ikemen_root.resolve(), label,
                 files=set_actions(label, 4), scope=set_domain())
