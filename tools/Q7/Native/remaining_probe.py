"""Instrument the remaining refused sites. An observation is never a constant-ID or pair-link proof."""
from pathlib import Path
import argparse
import observe


def instrument(engine, observed):
    src = engine / 'src'
    root = src / 'root_probe.go'
    observe.replace(root, 'old := auditContextNow\n\tstate := c.ss.no',
                    'q7Done := q7Set(c, sb, initializing)\n\told := auditContextNow\n\tstate := c.ss.no')
    observe.replace(root, 'return func() { auditContextNow = old }',
                    'return func() { q7Done(); auditContextNow = old }')
    raw = Path(__file__).with_name('remaining.go.in').read_bytes()
    (src / 'q7.go').write_bytes(raw.replace(b'\r\n', b'\n'))


CASES = {}
for seat, forward in ((1, 'R'), (2, 'L')):
    for palette in (1, 3):
        for name, opponent in [('other', 'Terry98'), ('mirror', 'Rugal2002')]:
            CASES[f'rugal-{name}-{seat}-{palette}'] = dict(
                side=seat, slot=palette, actor='Rugal2002', peer=opponent, seed=1337,
                rounds=1, stop=8, seconds=30, keys=[], peer_life=None)
    for palette in (1, 2, 7):
        keys = [dict(Side=seat, From=t, To=t+1, Keys=key) for t, key in
                [(8, 'D'), (10, 'D' + forward), (12, forward + 'x')]]
        CASES[f'zero-{seat}-{palette}'] = dict(
            side=seat, slot=palette, actor='CloneZero2000', peer='Terry98', seed=1337,
            rounds=1, stop=150, seconds=30, keys=keys, peer_life=None)
    for guard, key in [('stand', forward), ('crouch', 'D' + forward)]:
        CASES[f'zero-{guard}-{seat}'] = dict(
            side=seat, slot=1, actor='CloneZero2000', peer='Terry98', seed=1337,
            rounds=1, stop=150, seconds=30, peer_life=None,
            keys=[*keys, dict(Side=3-seat, From=1, To=110, Keys=key)])


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    for field in ('work', 'engine', 'libs', 'archives'):
        p.add_argument('--' + field, required=True, type=Path)
    p.add_argument('--case', choices=CASES)
    p.add_argument('--build-only', action='store_true')
    a = p.parse_args()
    root = a.work.resolve()
    observe.guard(root)
    if not a.case:
        root.mkdir()
        observe.stage(root, a.engine.resolve(), a.libs.resolve(), a.archives.resolve(), instrument, right=-20)
    if not a.build_only:
        for case in ([a.case] if a.case else CASES):
            observe.match(root, case, **CASES[case])
