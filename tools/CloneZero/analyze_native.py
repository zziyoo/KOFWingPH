import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
d = json.loads((ROOT / 'docs/clone-zero-import/native-probe.json').read_text(encoding='utf-8'))
by = {c['case']: c for c in d['cases']}


def runs(states):
    out = []
    for s in states:
        if out and out[-1]['st'] == s['st']:
            out[-1]['end'] = s['f']
        else:
            out.append({'st': s['st'], 'f': s['f'], 'end': s['f'], 'tm': s['tm'], 'x': s['x'], 'y': s['y'], 'lf': s.get('lf', 0)})
    return out


HIT_STATES = set(range(5000, 5200))
GUARD_READY = {120, 121, 130, 131, 140, 141}
GUARD_HIT = {150, 151, 152, 153}


def hit_summary(name):
    c = by[name]
    p1 = runs(c['p1States'])
    p2 = runs(c['p2States'])
    move = next((r for r in p1 if r['st'] not in (0, 20, 21, 40, 50, 52, 12)), None)
    hit = next((r for r in p2 if r['st'] in HIT_STATES), None)
    if not hit:
        return {'case': name, 'damage': c['damage'], 'hit': None, 'p2': p2[:8]}
    # duration in hit states = from hit.f until first non-hit state
    after = next((r for r in p2 if r['f'] > hit['f'] and r['st'] not in HIT_STATES), None)
    return {
        'case': name, 'damage': c['damage'],
        'moveState': move['st'] if move else None, 'moveStart': move['f'] if move else None,
        'moveEnd': (move['end'] if move else None),
        'hitFrame': hit['f'], 'hitDelayFromMoveStart': hit['f'] - move['f'] if move else None,
        'hitDuration': (after['f'] - hit['f']) if after else None,
        'afterState': after['st'] if after else None,
        'p2': [(r['st'], r['f'], r['end'], round(r['x'], 1), round(r['y'], 1), r['lf']) for r in p2[:12]],
    }


def block_summary(name):
    c = by[name]
    p2 = runs(c['p2States'])
    guard_hit = next((r for r in p2 if r['st'] in GUARD_HIT), None)
    if not guard_hit:
        return {'case': name, 'damage': c['damage'], 'blocked': False, 'p2': p2[:10]}
    after = next((r for r in p2 if r['f'] > guard_hit['f'] and r['st'] not in GUARD_HIT and r['st'] not in GUARD_READY), None)
    return {
        'case': name, 'damage': c['damage'], 'blocked': True,
        'guardHitFrame': guard_hit['f'], 'guardHitState': guard_hit['st'],
        'guardDuration': (after['f'] - guard_hit['f']) if after else None,
        'afterState': after['st'] if after else None,
        'p2': [(r['st'], r['f'], r['end'], round(r['x'], 1), r['lf']) for r in p2[:12]],
    }


print('==== HITS ====')
for n in sorted(by):
    if n.startswith('hit_'):
        s = hit_summary(n)
        print(s['case'], 'dmg', s['damage'], 'move', s.get('moveState'), s.get('moveStart'), '->', s.get('moveEnd'),
              'hit@', s.get('hitFrame'), 'delay', s.get('hitDelayFromMoveStart'), 'dur', s.get('hitDuration'),
              'after', s.get('afterState'))
        print('   p2', s.get('p2'))
print('==== BLOCKS ====')
for n in sorted(by):
    if n.startswith('block_'):
        s = block_summary(n)
        print(s['case'], 'dmg', s['damage'], 'blocked', s.get('blocked'), 'guardState', s.get('guardHitState'),
              'guard@', s.get('guardHitFrame'), 'dur', s.get('guardDuration'), 'after', s.get('afterState'))
        print('   p2', s.get('p2'))
print('==== GUARD MISMATCH ====')
for n in ('guard_mismatch_low_400_standing', 'guard_mismatch_high_600_crouch'):
    s = hit_summary(n)
    print(n, 'dmg', s['damage'], 'hit@', s.get('hitFrame'), 'dur', s.get('hitDuration'), 'p2', s.get('p2'))
print('==== MOVEMENT ====')
for n in ('walk_forward', 'short_hop', 'high_jump', 'run', 'back_dash'):
    c = by[n]
    print(n, 'p1 states', [(r['st'], r['f'], r['end'], round(r['x'], 2), round(r['y'], 2)) for r in runs(c['p1States'])[:8]],
          'p1MaxY', round(c['p1MaxY'], 2), 'xrange', round(c['p1MinX'], 2), round(c['p1MaxX'], 2))
print('==== THROW ====')
for n in ('throw_C_hit', 'throw_D_hit'):
    c = by[n]
    print(n, 'damage', c['damage'], 'p1', [(s['f'], s['st'], s['tm']) for s in c['p1States'][:8]],
          'p2', [(s['f'], s['st'], s['tm'], s['lf']) for s in c['p2States'][:14]])
print('==== COUNTER / DEFENSE ====')
for n in ('counter_5a_far', 'counter_5c_near', 'counter_2c', 'defense_5a_chain'):
    c = by[n]
    print(n, 'damage', c['damage'], 'v5 entry/hit', c['p1Var5AtEntry'], c['p1Var5AtHit'],
          'fv1', c['p1Fvar1AtHit'], 'hitdefDamage', c['p1HitDefDamageMax'],
          'defense before/after', c['p2DefenseBefore'], c['p2DefenseAfter'],
          'lifeChanges', c['lifeChanges'])
print('==== MIRROR / CORNER ====')
for n in ('mirror_hit_200', 'mirror_block_200', 'corner_right_hit_210', 'corner_right_block_210',
          'corner_left_hit_210', 'corner_left_block_210'):
    c = by[n]
    print(n, 'damage', c['damage'], 'facing', c['p1FacingAtMove'], 'p1', c['p1StateSet'][:8],
          'p2', c['p2StateSet'][:8], 'p2X', round(c['p2MinX'], 1), round(c['p2MaxX'], 1))
print('==== SPECIAL 260/265 ====')
for n in ('special260_hit', 'special260_whiff', 'special265_from_2a_hit', 'special265_from_5c_hit',
          'special265_from_5c_block'):
    c = by[n]
    print(n, 'damage', c['damage'], 'p1', [(s['f'], s['st'], s['tm'], round(s['x'], 1), s.get('hd'))
                                            for s in c['p1States'][:12]],
          'p2', [(s['f'], s['st'], s['tm'], round(s['x'], 1), round(s['y'], 1), s['lf'])
                 for s in c['p2States'][:14]])
