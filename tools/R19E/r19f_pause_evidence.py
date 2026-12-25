"""Audit pinned original State 300 hitstop; never exports runtime character data."""
import argparse
import hashlib
import itertools
import json
from pathlib import Path
import re

PINS = {
    'engine': 'IKEMEN GO',
    'commit': '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0',
    'capture_profile': 'Stage28',
    'terry_archive_sha256': '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698',
    'executable_sha256': 'e90a5f60e8e5e05722d94e4551b1572f0b0ed862665f0bdc8c20d545e9e2b4b3',
    'config_sha256': '7732670d10806157c548420949df3e65b906e2cbe6e1a0f456e467b0d7be256c',
    'rng_seed': 1337,
}
EXPECTED = tuple(itertools.product((1,2),(0,2),('hit','guard')))


def require(test, reason):
    if not test:
        raise ValueError(reason)


def load(path):
    return json.loads(path.read_bytes())


def pick(row, seat):
    owners = [c for c in row['chars'] if c['pn'] == seat]
    require(len(owners) == 1, f"frame {row['frame']}: missing or ambiguous seat {seat}")
    return owners[0]


def verify_case(directory, case, seat, mode, outcome):
    require(re.fullmatch(r'[a-zA-Z0-9][a-zA-Z0-9_-]{0,127}',case), 'invalid case label')
    require((seat,mode,outcome) in EXPECTED, 'unexpected seat/mode/outcome')
    directory = Path(directory)
    run = load(directory/'run-metadata.json')
    require(all(type(run.get(k)) is type(v) and run[k] == v for k,v in PINS.items()), 'run provenance pin mismatch')
    require(run.get('executed_cases', []).count(case) == 1, f'{case}: not listed exactly once in run')
    meta = load(directory/f'{case}-metadata.json')
    linked = ('executable_sha256','config_sha256','rng_seed')
    require(meta.get('case') == case and all(type(meta.get(k)) is type(run[k]) and meta[k] == run[k] for k in linked),
            f'{case}: case provenance pin mismatch')
    raw = (directory/f'{case}.jsonl').read_bytes()
    digest = hashlib.sha256(raw).hexdigest()
    require(meta.get('trace_sha256') == digest, f'{case}: trace digest mismatch')
    require(f'COMBAT_RESEARCH_DONE {case}'.encode() in (directory/f'{case}-stderr.txt').read_bytes().splitlines(),
            f'{case}: no exact research completion marker')
    by_frame = {}
    for line in raw.splitlines():
        row = json.loads(line)
        require(row.get('case') == case, f'{case}: trace row references a different case')
        phase = row['phase']
        if phase not in ('after-collision','end'):
            continue
        frame = row['frame']
        require(type(frame) is int and (frame,phase) not in by_frame, f'{case}: invalid or duplicate frame/phase')
        by_frame[frame,phase] = row
    require(bool(by_frame), f'{case}: no phase data')
    ordered = sorted({f for f,_ in by_frame})
    require(ordered[0] <= 1 and ordered[-1] >= 34 and
            list(range(ordered[0],ordered[-1]+1)) == ordered and
            len(by_frame) == len(ordered)*2, f'{case}: incomplete or gapped phase data')
    target = 3-seat
    candidates = [(f, p) for f in ordered for p in (1,2)
                  if pick(by_frame[f,'after-collision'],p)['gethit']]
    require(candidates == [(16,target),(33,target)], f'{case}: expected exactly two contacts vs seat {target}, got {candidates}')
    contacts = []
    for f,p in candidates:
        phase = by_frame[f,'after-collision']
        owner, defender = pick(phase,seat),pick(phase,p)
        require(owner['state'] == 300 and defender['hitId'] == 30, f'{case} F{f}: not a State 300 contact')
        require(owner['vars']['var10'] == mode, f'{case} F{f}: actual attacker mode does not match')
        require(defender['guarded'] is (outcome == 'guard'), f'{case} F{f}: resolved hit/guard does not match')
        slot = owner['vars'].get('helper40000var0')
        require(isinstance(slot,list) and len(slot) == 1 and type(slot[0]) is int and slot[0] == 0,
                f'{case} F{f}: expected unique zero slot from attacking root, got {slot}')
        hitdef = owner['hitDef']
        require(hitdef['hitPause'] == [11,13] and hitdef['guardPause'] == [11,11],
                f'{case} F{f}: declared HitDef pauses differ from pinned witness')
        owner_end = pick(by_frame[f,'end'],seat)
        require((owner['hitPause'],owner_end['hitPause'],defender['hitShake']) ==
                (12,11,11 if outcome=='guard' else 13), f'{case} F{f}: applied pauses differ')
        contacts.append(dict(frame=f, helper40000var0=slot[0], hitPause=hitdef['hitPause'], guardPause=hitdef['guardPause'],
                             actorAfterCollision=owner['hitPause'], actorAtEnd=owner_end['hitPause'],
                             defenderAtContact=defender['hitShake']))
    return dict(case=case, traceSha256=digest, attacker=seat, modeVar10=mode, outcome=outcome, contacts=contacts)


def verify_matrix(cases):
    results = {}
    for directory, case, seat, mode, outcome in cases:
        key = seat,mode,outcome
        require(key not in results, f'duplicate matrix cell: {key}')
        results[key] = verify_case(directory,case,seat,mode,outcome)
    missing = [key for key in EXPECTED if key not in results]
    return dict(provenance=dict(PINS), scope='pinned-original-engine-witness-only',
                matrixComplete=not missing, validatedCases=len(results),
                validatedContacts=sum(len(x['contacts']) for x in results.values()),
                missing=missing, cases=[results[key] for key in sorted(results)],
                battleCoreVerified=False, releaseAccepted=False)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--case', action='append', nargs=5, required=True,
                        metavar=('SEAT','MODE','OUTCOME','DIRECTORY','CASE'))
    args = parser.parse_args()
    try:
        result = verify_matrix((Path(directory),name,int(seat),int(mode),outcome)
                               for seat,mode,outcome,directory,name in args.case)
    except (ValueError, KeyError, TypeError, OSError) as error:
        parser.exit(2,f'evidence rejected: {error}\n')
    print(json.dumps(result,indent=2))
    return 0 if result['matrixComplete'] else 1


if __name__=='__main__':
    raise SystemExit(main())
