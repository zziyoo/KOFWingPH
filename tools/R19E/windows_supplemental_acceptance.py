"""Run mirrored supplemental Windows/Vulkan inputs against an isolated owned fighter.

The registrar still produces the same four-action baseline. This audit explicitly adds
native rehearsal rules for reversal and cancel (not a claim that those controllers were
converted), and uses a physical crossing jump before the relative-direction source move.
No case injects contact history; the original installed game and settings are not used.
"""
import argparse
import os
from pathlib import Path
import subprocess
import sys

from windows_whole_acceptance import ROOT, digest, prepare, read, records, write

REPLAY=ROOT/'tools/R19E/fixtures/owned-supplemental.json'
JAB, DOUBLE, RUN, POSE = (f'OwnedMultiState{state}' for state in (73,88,77,164))
KEYS = {
    'LightPunch': ('J','Comma'), 'HeavyPunch': ('K','Period'), 'LightKick': ('U','Slash'),
    'HeavyKick': ('I','Semicolon'), 'Up': ('W','Up'), 'InitialForward': ('D','Left'),
    'NewForward': ('A','Right'),
}
MENU = ('1:down:Key1','2:up:Key1','5:down:J','6:up:J','7:down:Comma','8:up:Comma','9:down:Enter','10:up:Enter')


def events(case,seat):
    yield from MENU
    for move in case['events']:
        frame,role,edge,button=move.split(':')
        key=KEYS[button][seat if role=='actor' else 1-seat]
        yield f'{int(frame)+28}:{edge}:{key}'


def evaluate(text,code,case,seat):
    rows=records(text,'MoveAudit')
    actor=[row for row in rows if row['fighter']==str(seat)]
    other=[row for row in rows if row['fighter']==str(1-seat)]
    source_actors=[row for row in records(text,'SourceProgramAudit') if row['fighter']==str(seat)]
    rev=[row for row in records(text,'ReversalAudit') if row['fighter']==str(seat) and row['reversed']!='-1']
    errors=[s for s in text.splitlines() if s.startswith(('ERROR:','SCRIPT ERROR:')) or 'fallback=geometry' in s or 'geometric fallback' in s]
    checks={'vulkan':code==0 and 'Vulkan ' in text and 'Forward+' in text,'noErrors':not errors,
        'retired':bool(actor and other) and actor[-1]['move']=='-' and actor[-1]['state']=='Standing'}
    lost=[int(a['health'])-int(b['health']) for a,b in zip(other,other[1:]) if a['health']!=b['health']]
    name=case['name']
    if name.startswith('reversal'):
        checks['enteredBothMoves']=any(x['move']==JAB for x in actor) and any(x['move']==POSE and x['elapsed']=='2' for x in other)
        if name=='reversal-active':
            rev_frame=rev[0]['logic'] if rev else None
            a=next((x for x in actor if x['logic']==rev_frame),{})
            b=next((x for x in other if x['logic']==rev_frame),{})
            checks['confirmedLiveStrike']=bool(rev) and len({x['reversed'] for x in rev})==1 and rev[0]['tick']=='2'
            checks['actualIndependentHitStops']=a.get('move')==JAB and b.get('move')==POSE and a.get('stop')=='4' and b.get('stop')=='3'
            checks['noDamage']=not lost
        else:
            hit=next(((x,y) for x,y in zip(other,other[1:]) if x['health']!=y['health']),None)
            checks['latePoseDoesNotReverse']=not rev and bool(hit) and hit[0]['move']==POSE and int(hit[0]['elapsed'])>=2
            checks['jabDamage']=lost==[29]
    elif name.startswith('cancel'):
        direct=[(a,b) for a,b in zip(actor,actor[1:]) if a['move']==JAB and b['move']==DOUBLE]
        checks['jabStarted']=any(x['move']==JAB and x['elapsed']=='0' for x in actor)
        if name=='cancel-hit':
            checks['confirmedHit']=bool(lost) and lost[0]==29
            checks['directSourceCancel']=len(direct)==1 and int(direct[0][0]['elapsed']) in (5,6) and direct[0][1]['elapsed']=='0' and any(
                x['move']==DOUBLE and x['tick']=='0' and x['logic']==direct[0][1]['logic'] for x in source_actors)
        else:
            checks['whiffRetainsFullJab']=not lost and all(a['elapsed']=='8' for a,_ in direct) and any(x['move']==JAB and x['elapsed']=='8' for x in actor)
    elif name=='side-switch':
        run=[x for x in actor if x['move']==RUN]
        switch=next((x for x in other if run and x['logic']==run[0]['logic']),None)
        signed=1 if seat==0 else -1
        checks['physicalCrossover']=bool(switch and run) and any(x['state']=='Airborne' for x in actor) and (
            int(run[0]['x'])-int(switch['x']))*signed>0 and run[0]['facing']==('Left' if seat==0 else 'Right')
        checks['heldNewForwardAndReleased']=bool(run) and (int(run[-1]['x'])-int(run[0]['x']))*signed<0 and 15<=int(run[-1]['elapsed'])<=18
        checks['noDamage']=not lost
    else:
        raise ValueError('unknown replay '+name)
    return {'ok':all(checks.values()),'checks':checks,'healthChanges':lost,'reversedStrikeRecords':rev,'errors':errors}


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--godot',type=Path,required=True)
    p.add_argument('--output',type=Path,required=True)
    p.add_argument('--visual',type=Path,default=ROOT/'data/characters/terry98-mvp-d-mode2')
    spec=read(REPLAY)
    p.add_argument('--case',action='append',choices=[x['name'] for x in spec['cases']])
    a=p.parse_args()
    if sys.platform!='win32':
        p.error('requires the authorized Windows Vulkan environment')
    out=a.output.resolve()
    out.mkdir(parents=True,exist_ok=False)
    preview=prepare(out,a.visual)
    fighter=read(out/'fighter.json')
    fighter['movement'].update(spec['movementOverrides'])
    moves={move['moveId']:move for move in fighter['moves']}
    for mid,overlay in spec['moveOverrides'].items():
        moves[mid].update(overlay)
    write(out/'supplemental-fighter.json',fighter)
    write(out/'script-evidence.json',{'wire':spec,'scriptSha256':digest(REPLAY),
        'baseFighterSha256':digest(out/'fighter.json'),'rehearsalFighterSha256':digest(out/'supplemental-fighter.json')})
    results=[]
    for case in spec['cases']:
        if a.case and case['name'] not in a.case:
            continue
        for seat in (0,1):
            name=f'{case["name"]}-p{seat+1}'
            folder=out/name
            folder.mkdir()
            log=folder/'game.log'
            settings=folder/'roaming/Godot/app_userdata/NewKOF'
            settings.mkdir(parents=True)
            write(settings/'settings.json',{'schemaVersion':1,'language':'zh_CN'})
            cmd=[str(a.godot.resolve()),'--path',str(ROOT),'--rendering-method','forward_plus','--rendering-driver','vulkan',
                 '--audio-driver','Dummy','--disable-vsync','--fixed-fps','60','--resolution','960x540','--log-file',str(log),'--',
                 '--frozen-default-bindings','--capture-input-only','--move-audit','--reversal-audit','--sprite-frame-audit',
                 f'--duel={case["distance"]}',f'--p1-fighter-file={out/"supplemental-fighter.json"}',
                 f'--p2-fighter-file={out/"supplemental-fighter.json"}',f'--p1-visual={preview}',f'--p2-visual={preview}',
                 f'--shot={folder/"end.png"}','--shotframes=118',*['--renderkey='+key for key in events(case,seat)]]
            info=subprocess.STARTUPINFO()
            info.dwFlags|=subprocess.STARTF_USESHOWWINDOW
            info.wShowWindow=subprocess.SW_HIDE
            write(folder/'args.json',cmd)
            env={**os.environ,'APPDATA':str(folder/'roaming'),'LOCALAPPDATA':str(folder/'local')}
            with (folder/'console.log').open('w',encoding='utf-8') as console:
                proc=subprocess.run(cmd,cwd=ROOT,env=env,stdout=console,stderr=subprocess.STDOUT,timeout=90,startupinfo=info)
            result=evaluate(log.read_text(encoding='utf-8-sig') if log.is_file() else '',proc.returncode,case,seat)
            results.append({'name':name,'seat':seat,**result})
            write(out/'summary.json',results)
            print(name,'PASS' if result['ok'] else 'FAIL',flush=True)
    return 0 if results and all(r['ok'] for r in results) else 1


if __name__=='__main__':
    raise SystemExit(main())
