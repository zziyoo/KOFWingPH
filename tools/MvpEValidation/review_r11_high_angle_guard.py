"""Review recorded High Angle guards by actual attack phase, without replaying the game."""
import argparse
import hashlib
import json
from pathlib import Path
import re

ROOT=Path(__file__).resolve().parents[2]


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--run-id',required=True)
    options=parser.parse_args()
    base=ROOT/'docs/mvp-e/e5/r11'
    source=base/f'{options.run_id}-results.json'
    original=json.loads(source.read_text(encoding='utf-8'))
    profile_path=ROOT/'data/characters/terry98-mvp-d-default/default.fighter.json'
    profile=json.loads(profile_path.read_text(encoding='utf-8-sig'))
    definitions={move['moveId']:move for move in profile['moves']}
    reviewed=[]
    for row in original:
        result={'case':row['case'],'recorded_status':row['status'],'review_status':'verified'}
        if row['case'].endswith('guard'):
            log=ROOT/f"local-mugen/r11-{options.run_id}-{row['case']}.log"
            assert hashlib.sha256(log.read_bytes()).hexdigest()==row['log_sha256']
            text=log.read_text(encoding='utf-8-sig')
            seat=int(row['case'][1])-1
            actors={int(data['logic']):data for line in text.splitlines()
                if line.startswith('[MoveAudit]') and f'fighter={seat} ' in line
                for data in [dict(re.findall(r'(\w+)=([^ ]*)',line))]}
            helpers={int(c['logic']) for c in row['helper_contacts']}
            contacts=[]
            for change in row['health_changes']:
                assert change['after']=='Blockstun' and change['vy']==0
                if change['tick'] in helpers:
                    assert change['damage']==9 and abs(change['vx'])==10.5
                    continue
                actor=actors[change['tick']];move=definitions[actor['move']]
                active=int(actor['elapsed'])-move['startupFrames']
                attack=next(a for a in move['attacks'] if a['firstActiveFrame']<=active<=a['lastActiveFrame'])
                velocity=attack['blockKnockback']
                assert change['damage']==7 and abs(change['vx'])==velocity['numerator']/velocity['denominator']
                pause=int(actor['stop'])
                assert pause==attack['hitstopByOutcome']['block']['attackerFrames']
                contacts.append({'tick':change['tick'],'move':actor['move'],'elapsed':int(actor['elapsed']),
                    'active_frame':active,'contact_group':attack['contactGroup'],'observed_vx':change['vx'],
                    'attacker_hitstop':pause})
            assert contacts and contacts[0]['contact_group']==2
            assert row['status']=='FAILED' and row['reason']=='native initial guard contact is stationary'
            result.update(melee_contacts=contacts,reason='Mid-distance phase1 missed; first actual contact is phase2, correctly10.5. Original script incorrectly assumed first observed hit was phase1.')
        else:assert row['status']=='verified'
        reviewed.append(result)
    assert len(reviewed)==12
    output={'original_results_sha256':hashlib.sha256(source.read_bytes()).hexdigest(),
            'profile_sha256':hashlib.sha256(profile_path.read_bytes()).hexdigest(),
            'scope':'Review of unchanged recorded samples; original4 FAILED rows retained. Separate near-distance phase1 runtime cases required.',
            'results':reviewed}
    (base/f'{options.run_id}-reviewed-results.json').write_text(json.dumps(output,indent=2)+'\n',encoding='utf-8')
    print('Reviewed12 unchanged recordings: actual phase2 guard contacts match10.5; phase1 was out of range')


if __name__=='__main__':main()
