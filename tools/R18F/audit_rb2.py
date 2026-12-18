"""Audit every RB2 human root and compare legacy attack controls with prior accepted profiles."""
from pathlib import Path
import argparse
import json
import re
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'R18E'))
from audit_terry_routes import build as original_routes
from build_charges import ROOT,read_json,require

def audit(baseline=None):
    old=original_routes()
    p=ROOT/'data/characters/terry98-mvp-d-mode1/mode1.fighter.json'
    f=read_json(p)
    commands={c['commandId']:c for c in f['commands']}
    mapped={}
    source=[]
    for row in old['humanRoutes']:
        n=row['sourceStates'].get(1)
        if n is None:continue
        source.append(row)
        if n<1000 and n!=160:continue
        matches=[]
        for m in f['moves']:
            num=re.search(r'\d+',m['moveId'])
            if not num or int(num[0])!=n or m.get('isFollowUp'):continue
            c=commands[m['commandId']]
            aliases=[a for a in commands.values() if a.get('aliasOf')==c['commandId']]
            matches.append(dict(move=m['moveId'],commandIDs=[x['commandId'] for x in [c,*aliases]],
                frames=[m['startupFrames'],m['activeFrames'],m['recoveryFrames']],
                starts=m['allowedFrom'],buffer=m.get('actionBufferFrames',0),
                buttons=[x['buttons'] for x in [c,*aliases]],
                powerBase=m.get('powerCost',0),inMax=m.get('requiresMaxMode',False)))
        require(matches,f'Missing State {n}')
        mapped[n]=matches
    require(len(mapped)==17 and len(mapped)-1==16,'unexpected enabled RB2 command coverage')
    legacy={}
    for mode in ('default','mode2'):
        target=ROOT/'data/characters'/f'terry98-mvp-d-{mode}'/f'{mode}.fighter.json'
        newer=read_json(target)
        require(any(m['moveId']=='TerryTaunt160' for m in newer['moves']),'missing shared taunt')
        if baseline:
            old_profile=read_json(baseline/target.relative_to(ROOT))
            for field,idkey,key in [('moves','moveId','TerryTaunt160'),('commands','commandId','TerryTaunt160')]:
                require([v for v in newer[field] if v[idkey]!=key]==old_profile[field],f'{mode}: older {field} changed')
            legacy[mode]={'movesUnchanged':len(old_profile['moves']),'commandsUnchanged':len(old_profile['commands'])}
    cover={'C': ['TerryHeavyPunchThrow800'], 'D':['TerryHeavyKickThrow805'],
           'AB':['TerryDodgeForward700','TerryDodgeBack710','TerryDodgeForward700N'],
           'CD':['TerryGroundBlowback250','TerryAirBlowback650'],
           'ABC':['TerryMaxActivate750'], '6A':['TerryBackKnuckle300'], '3C':['TerryRisingUpper310']}
    for ids in cover.values():
        require(set(ids)<={m['moveId'] for m in f['moves']},'missing inherited controls')
    no_leak={'TerryPowerDunk1400','TerryMowCharge1550','TerryPowerHighAngleGeyser3100','TerryMaxBusterWolf3250'}
    require(not no_leak & {m['moveId'] for m in f['moves']},'non-RB2 route leaked')
    return dict(sourceSHA256=old['sourceSha256'],eachDirectBranch=source,
        rb2StateMap=mapped,legacy=legacy,sharedControls=cover,globalExDisabled=[110,720,760])

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--baseline',type=Path);p.add_argument('--out',type=Path,required=True)
    a=p.parse_args()
    report=audit(a.baseline)
    a.out.write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n')
    print('RB2:',len(report['rb2StateMap'])-1,'source special/super bodies + taunt;',
          len(report['eachDirectBranch']),'direct CMD branches, including movement and optional EX gates')
