"""Check published receipt pins separately from actual archive regeneration."""
from dataclasses import replace
import json
import re

from birth import (ROOT, PACKS, REQUESTS, archive_inputs, digest, historical, require,
                   current_policy, selection, wire, q65_bytes)


def reviewed():
    source = (ROOT/'core/BattleCore/Combat/SourceOwnedRootBirth.cs').read_text()
    pins = re.findall(r'^\s*"([0-9a-f]{64})",?$', source, flags=re.M)
    require(len(pins) == len(set(pins)) == 8, 'unexpected review set')
    return set(pins)


def check_historical():
    current_policy('Terry98')
    published = historical()
    require(published.keys() == REQUESTS['Terry98'].keys(), 'Q7 slot coverage')
    require({digest(v) for v in published.values()} <= reviewed(), 'Terry receipt drift')
    a, b = (json.loads(published[i]) for i in (1, 4))
    require(a['actSha256'] == b['actSha256'] and a['rgbaSha256'] == b['rgbaSha256'] and
            a['localPlanSha256'] != b['localPlanSha256'] and
            digest(wire(dict(a, slot=4))) not in reviewed(), 'same ACT exchanged local plan')
    print('Q7 public metadata matched 4 pins. No ZIP execution in this check.')


def check_source(archives, owner, products):
    path, = [p for p in archives.glob('*.zip') if digest(p.read_bytes()) == PACKS[owner]]
    def reject(call):
        try:
            call()
        except ValueError:
            return
        raise AssertionError('accepted changed inputs')
    source, air, _, _ = archive_inputs(path)
    require(source.act_selection is None, 'implicit ACT')
    reject(lambda: selection(source, air))
    for bad in ('13', '01', 1, True):
        reject(lambda: archive_inputs(path, act_request=bad))
    original = None
    for slot, request in REQUESTS[owner].items():
        source, air, _, _ = archive_inputs(path, act_request=request)
        receipt = (products/f'birth-{slot}.json').read_bytes()
        data = json.loads(receipt)
        require(digest(receipt) in reviewed() and data['owner'] == owner and
                data['slot'] == slot and not data['dependencyClosed'] and not data['finalLinked'] and
                all(data[key] == val for key, val in selection(source, air).items()), 'archive receipt drift')
        if owner == 'Terry98':
            require(digest((products/f'local-{slot}.json').read_bytes()) == data['localPlanSha256'],
                    'unlinked plan mismatch')
        if original is None:
            original = source.act_selection
        else:
            source.act_selection = original
            reject(lambda: selection(source, air))
    source, air, _, _ = archive_inputs(path, act_request='def-default')
    reject(lambda: selection(source, air+' '))
    saved = source.act_selection
    source.act_selection = replace(saved, slot=1)
    reject(lambda: selection(source, air))
    source.act_selection = saved
    source.sprite_source = (source.sprite_source[0], b'')
    reject(lambda: selection(source, air))
    motion = json.loads((products/'motion.json').read_bytes())
    q65_bytes(owner, motion)
    if owner == 'Terry98':
        from verify_motion import legacy_bytes
        require(legacy_bytes(owner, (products/'motion.json').read_bytes()) ==
                (products/'motion-legacy.json').read_bytes(), 'wrong reviewed legacy order')
    print(owner, 'archive selections, motion identity and negative cases passed')


if __name__ == '__main__':
    from argparse import ArgumentParser
    from pathlib import Path
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('--archives', type=Path, required=True)
    parser.add_argument('--products', type=Path, required=True)
    parser.add_argument('--owner', choices=REQUESTS, required=True)
    args = parser.parse_args()
    check_historical()
    check_source(args.archives, args.owner, args.products)
