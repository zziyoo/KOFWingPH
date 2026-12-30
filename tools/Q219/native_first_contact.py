"""Read-only first-epoch comparison of the Q237/239/243 private captures."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path

from native_hit_funded import EXTRA, ADJACENT
from native_whiff_fallback import PINS, SEEDS, control_rows, require, whiff


def inspect(events, root, pos, seat):
    actor, target = 56+seat, 57-seat
    forward = 8 >> seat
    back = 12-forward

    def rows(tag):
        return [(t, val) for (k,t),values in events.items() if k == tag for val in values]

    def keys(t):
        return tuple(map(int, events['STEP',t][0].split()[:2]))

    # Find events before checking their spacing. No constant match tick selects
    # the first launch, return, stopping edge, ordinary X or recast.
    (cast, first), (press, choice), (retry, next_choice) = rows('CHOICE')
    power = int(root(0,0)[8])
    stock = power-1000
    require(first == f'{actor}/2000/{power}' and choice == f'{actor}/200/{stock}',
            'first two state choices')
    require([keys(t) for t in range(cast-14,cast+1)] ==
            [(forward,0)] + [(back,0)]*12 + [(forward,0),(128,0)] and
            [keys(t) for t in range(retry-3,retry+1)] ==
            [(forward,0),(back,0),(forward,0),(128,0)], 'first and fresh commands')
    birth, allocation = rows('ALLOC')[0]
    retire, removed = rows('RETIRE')[0]
    touch, contact = rows('ORDER')[0]
    require(allocation == f'{actor}/58/1' and removed == '58/2000' and
            contact == f'touch/58/{target}/3/1' and cast < birth < touch < touch+1 < retire < press,
            'first helper chronology')
    rise = next(t for t in range(retire,press) if root(t,1)[:3] == ['0','5120','1'])
    require(all(keys(t) == (0,0) for t in range(cast+1,rise+1)) and
            root(touch,1)[:3] == ['5000','0','0'] and root(touch,1)[5] == root(0,1)[5] and root(touch,1)[7:9] == ['1200','0'] and
            root(touch+1,1)[7:9] == ['950','150'] and
            all(root(rise,i)[0:5:4] == ['0','true'] for i in (0,1)) and
            all(root(t,0)[8] == str(stock) for t in range(cast,press+1)), 'paid stationary launch')
    stop = next(t for t in range(rise+1,press) if keys(t)[0] != forward)
    approach = next(t for t in range(rise+1,press) if keys(t)[1] != 0)
    away = next(t for t in range(stop,press) if keys(t)[0] == back)
    held = stop-rise-1
    for t in range(rise+1,press+1):
        owner_key = (forward if t < stop or t == press-1 else 128 if t == press else
                     back if away <= t < press-1 else 0)
        require(keys(t) == (owner_key,back if approach <= t < press-1 else 0), 'physical approach')
    require(approach-rise == 47 and press-1-approach == 61 and press-1-away == 12 and
            root(stop-1,0)[:3] == ['20','0',str(held)] and root(stop,0)[:3] == ['0','20','1'] and
            root(away-1,1)[:3] == ['20','0',str(away-approach)] and
            root(press-1,0)[:5] == ['20','0','13','20','true'] and
            root(press-1,1)[:5] == ['0','20','1','0','true'] and
            events['BUFFER',press] == [f'{actor}/x'] and
            events['READ',press] == [f'{actor}/x']*2, 'release and brake order')
    left = next(t for t in range(press,retry) if root(t,0)[:3] == ['0','200','1'])
    contacts = [(t,v) for t,v in rows('AIR') if press <= t <= left]
    writes = [(t,v) for t,v in rows('ORDER') if t < retry]
    expected = [(touch,contact),(touch+1,f'damage/{target}/250'),(touch+1,f'receive/{target}/150')]
    if contacts:
        require(contacts == [(press+2,f'{actor}/{target}/3e055c00/41900000')], 'wrong first overlap')
        expected.extend([(press+2,f'touch/{actor}/{target}/3/1'),(press+3,f'attack/{actor}/16'),
                         (press+3,f'damage/{target}/23'),(press+3,f'receive/{target}/13')])
    meter = stock + (16 if contacts else 0)
    require(writes == expected and root(left,0)[8] == str(meter) and
            root(left,1)[7:9] == (['927','163'] if contacts else ['950','150']) and
            next_choice == f'{actor}/{2000 if meter >= 1000 else 200}/{meter}', 'wrong payment or stock')
    require(events['BODY',press] == [f'{actor}/{int(pos(press-1,1)-pos(press-1,0)-34)}'],
            'mismatched body distance')
    return held, int(events['BODY',press][0].split('/')[1]), bool(contacts), stock, meter


def main():
    cli = ArgumentParser(description=__doc__)
    cli.add_argument('--prior',type=Path,required=True,help='private Q239 directory')
    cli.add_argument('--adjacent-dir',type=Path,required=True,help='existing private Q243 directory (read only)')
    args = cli.parse_args()
    cases = ['over', *EXTRA, *ADJACENT, 'saved', 'saved-low', 'stride', 'dry', 'stride-zero']
    counts = Counter()
    h = sha256()
    for seed,prefix in SEEDS.items():
        for base in (args.prior,args.adjacent_dir):
            for suffix,pin in zip('ab',PINS[seed]):
                folder = base/(prefix+suffix)
                require(sha256((folder/'Opening.test').read_bytes()).hexdigest() == pin and
                        sha256((folder/'data/system.zss').read_bytes()).hexdigest() == whiff.SYSTEM,
                        'unverified build')
        for seat in (0,1):
            for case in cases:
                base = args.adjacent_dir if case in EXTRA or case in ADJACENT else args.prior
                rows,ev,root,pos = control_rows(base/(prefix+'a'),base/(prefix+'b'),case,seat)
                require(ev['STEP',0][0].split()[2] == {1:'1264817709',123:'953755623'}[seed], 'seed')
                result = inspect(ev,root,pos,seat)
                counts[result] += 2
                h.update(('\n'.join(rows)+'\n').encode())
    require(counts == {(50,42,False,p,p):8 for p in (0,999,1000)} |
            {(51,39,False,p,p):8 for p in (0,999)} |
            {(52,36,True,0,16):8,(52,36,True,999,1015):40}, 'changed coverage')
    require(h.hexdigest() == '525d83b047fe829a01cd8eaaa053c1f9f5ecc6893ff8fab67f6c8ca9157648aa',
            'changed paired sample')
    for row,n in sorted(counts.items()):
        print(*row,n)
    print('native',sum(counts.values()),'frames',sum(counts.values())*940,'paired-sha256',h.hexdigest())


if __name__ == '__main__':
    main()
