"""Plot measured native and exported-package movement, removing only frozen repeats."""
import csv
import hashlib
import json
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT/'docs/mvp-e/e5/r11'


def read_csv(path):
    with path.open(encoding='utf-8') as stream: return list(csv.DictReader(stream))


def first_flight(values):
    result = [0.0]
    for value in values:
        if len(result)==1 and value<=0: continue
        if value==result[-1]: continue  # HitStop/SuperPause repeats; no motion advanced.
        result.append(value)
        if value<=0: break
    return result


def main():
    paths = {
        'native_geyser': ROOT/'local-mugen/r11-native-adv/geyser-a.jsonl',
        'package_geyser': OUT/'delivery-final-geyser/p1-A-normal-near-stand/target-ticks.csv',
        'native_buster': ROOT/'local-mugen/r11-native-buster-correct/buster-whiff.jsonl',
        'package_buster': OUT/'delivery-final-buster/p1-A-normal-far-whiff/ticks.csv'}
    ng = [json.loads(line) for line in paths['native_geyser'].read_text(encoding='utf-8').splitlines()]
    pg = read_csv(paths['package_geyser'])
    native_g = first_flight(-r['chars'][1]['pos'][1] for r in ng if 'chars' in r)
    player_g = first_flight(float(r['y']) for r in pg)
    assert len(native_g)==len(player_g)==47
    # Native integrates below the floor once before its next state controller
    # clamps PosY. Core clamps on the landing tick; retain that raw sample in CSV.
    g_error = max(abs(a-b) for a,b in zip(native_g,player_g) if a>0 and b>0)
    gravity_error = abs(.55-int(.55*65536)/65536)
    quantization_bound = gravity_error*45*46/2 + .001  # includes native float rounding
    assert g_error<=quantization_bound,(g_error,quantization_bound)
    nb = [json.loads(line) for line in paths['native_buster'].read_text(encoding='utf-8').splitlines()]
    positions = {}
    for row in nb:
        if 'chars' not in row: continue
        char = row['chars'][0]
        if char['state']==3200 and 35<=char['time']<=47:
            positions.setdefault(char['time'],char['pos'][0])
    native_b = [positions[t]-positions[35] for t in range(35,48)]
    pb = {int(r['elapsed']):float(r['x']) for r in read_csv(paths['package_buster'])
          if r['move']=='TerryPowerBusterWolf3200'}
    player_b = [pb[t]-pb[34] for t in range(34,47)]
    b_error = max(abs(a-b) for a,b in zip(native_b,player_b))
    assert b_error<.001,b_error
    with (OUT/'delivery-measured-trajectories.csv').open('w',encoding='utf-8',newline='') as stream:
        writer=csv.writer(stream);writer.writerow(('move','motion_tick','native','package','absolute_error'))
        for move,old,new in (('mode2-power-geyser-first-flight-height',native_g,player_g),
                             ('normal-buster-whiff-displacement',native_b,player_b)):
            for tick,(a,b) in enumerate(zip(old,new)):writer.writerow((move,tick,a,b,abs(a-b)))
    fig,axes=plt.subplots(1,2,figsize=(11,4),layout='constrained')
    for ax,old,new,title,ylabel in ((axes[0],native_g,player_g,'Mode2 Power Geyser: first flight','Height (world units)'),
                                   (axes[1],native_b,player_b,'Normal Buster Wolf: whiff','Forward displacement (world units)')):
        ax.plot(range(len(old)),[max(0,y) for y in old],label='Pinned Ikemen runtime',linewidth=2)
        ax.plot(range(len(new)),new,'x',label='Exported NewKOF Vulkan',markersize=3)
        ax.set(title=title,xlabel='Motion tick (frozen repeats excluded)',ylabel=ylabel)
        ax.grid(alpha=.2);ax.legend(fontsize=8)
    fig.savefig(OUT/'delivery-measured-trajectories.png',dpi=160)
    metadata={'source_sha256':{name:hashlib.sha256(path.read_bytes()).hexdigest() for name,path in paths.items()},
              'package_fingerprint':json.loads((OUT/'package-fingerprint.json').read_text(encoding='utf-8')),
              'geyser_max_airborne_height_error':g_error,'gravity_quantization_error_bound':quantization_bound,
              'native_final_raw_height':native_g[-1],'package_final_height':player_g[-1],
              'buster_max_position_error':b_error,
              'native_buster_distance':native_b[-1],'package_buster_distance':player_b[-1],
              'scope':'Measured first flight and whiff; frozen repeats excluded. Native final below-floor integration sample retained raw in CSV and clamped to0 only in plot; Core clamps on landing. Airborne error includes deterministic16.16 gravity quantization. Buster uses authoritative positionSteps; stored VelocityX remains0. No Wing dynamic curve claim.'}
    (OUT/'delivery-measured-trajectories.json').write_text(json.dumps(metadata,indent=2)+'\n',encoding='utf-8')
    print('Measured trajectories verified:',g_error,b_error)


if __name__=='__main__': main()
