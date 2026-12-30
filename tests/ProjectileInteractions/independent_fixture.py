"""One public attack source shared by the native probe, CLI and Boot."""
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
FIX = ROOT / 'tests/fixtures/generic-import/interactions'
sys.path.insert(0, str(ROOT / 'tools/MugenImporter'))
from mugen_importer.projectile_interactions import KEY, source_digest

TIMINGS = ((5, 5), (5, 7, 10))


def fixture(ticks):
    if ticks not in TIMINGS:
        raise ValueError('unknown launch schedule')
    base = (FIX / 'sample.cns').read_text(encoding='utf8')
    air = (FIX / 'sample.air').read_text(encoding='utf8')
    policy = json.loads((FIX / 'policy.json').read_text(encoding='utf8'))
    spec = policy[KEY]
    if spec['reviewedSourceSha256'] != source_digest({'wave.cmd': base}, air):
        raise ValueError('changed public sample')
    wave = base[base.index('[State 200, wave]'):base.index('[State 200, finish]')]
    rows = list(zip((9, 10, 11), ticks, (12, 15, 9)))
    text = base.replace(wave, ''.join(
        wave.replace('trigger1 = animelem = 2', f'trigger1=Time={tick}')
            .replace('projid = 9', f'projid = {pid}')
            .replace('projremovetime = 90', f'projremovetime = {ttl}')
            .replace('projhits = 1', 'projhits = 1\nprojpriority = 2')
            .replace('damage = 40,3', f'damage = {pid*5},{pid-7}')
        for pid, tick, ttl in rows))
    spec['reviewedSourceSha256'] = source_digest({'wave.cmd': text}, air)
    entry, = spec['projectiles']
    del entry['interaction']['priority']
    spec['projectiles'] = [dict(entry, projId=pid, prioritySource='ikemenSingleHit') for pid, _, _ in rows]
    return text, air, policy, rows


def independent_fixture(root, ticks, retain=False):
    text, air, policy, rows = fixture(ticks)
    if retain:
        # Explicit receiving fighter policy, applied before import.
        policy['fighter']['retainProjectileGuard'] = True
    cmd, anim, config = (root / name for name in ('wave.cmd', 'wave.air', 'policy.json'))
    cmd.write_text(text, encoding='utf8')
    anim.write_text(air, encoding='utf8')
    config.write_text(json.dumps(policy), encoding='utf8')
    return cmd, anim, config, rows
