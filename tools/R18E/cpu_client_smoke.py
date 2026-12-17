"""Godot headless actual CPU menu and transactional input source; restrict only the CPU's selectable roots in a throwaway fixture."""
import argparse
import json
from pathlib import Path
import subprocess
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/R17'))
from r17q_acceptance import tokens

CASES={
    'weak-charge':('TerryMowCharge',(1550,1551,1552)),
    'strong-charge':('TerryMowCharge',(1560,1561,1552)),
    'weak-dunk':('TerryPowerDunk',(1450,1455)),
}

def begins(rows, prefix):
    sequence=[]
    for row in rows:
        move=row.get('move','')
        if row.get('fighter')=='1' and move.startswith(prefix) and row.get('elapsed')=='0':
            n=int(move[len(prefix):]);entry=(row['logic'],n)
            if entry not in sequence:sequence.append(entry)
    return [entry[1] for entry in sequence]

def match(god, folder, name, prefix, wanted):
    folder.mkdir(parents=True,exist_ok=True)
    stock=json.loads((ROOT/'data/roster.json').read_text(encoding='utf-8-sig'))
    cpu=stock['characters'][1]
    stock['characters'][0],stock['characters'][1]=cpu,stock['characters'][0]
    profile=json.loads((ROOT/cpu['fighterPath'][6:]).read_text(encoding='utf-8-sig'))
    existing={m['moveId'] for m in profile['moves']}
    assert {prefix+str(i) for i in wanted}<=existing
    profile['moves']=[m for m in profile['moves'] if m['moveId'] in {prefix+str(i) for i in wanted}]
    source=folder/'fighter.json';source.write_text(json.dumps(profile,ensure_ascii=False))
    cpu['fighterPath']=source.as_posix()
    # Keep the real artwork/sound binding. Official roster stays untouched.
    roster=folder/'roster.json';roster.write_text(json.dumps(stock,ensure_ascii=False))
    log=folder/'client.log'
    command=[str(god),'--headless','--path',str(ROOT),'--fixed-fps','60','--log-file',str(log),'--',
             '--ui-auto-start=cpu','--ui-mode2',f'--ui-roster={roster}','--ui-auto-stage=wing-twin-dragon-tower',
             '--ui-quit-frame=1800','--move-audit','--sprite-frame-audit','--ai-tactic=offensive','--ai-seed=1']
    proc=subprocess.run(command,timeout=50,stdout=subprocess.DEVNULL,stderr=subprocess.STDOUT)
    text=log.read_text()
    errors=[x for x in text.splitlines() if x.startswith(('ERROR:','SCRIPT ERROR:'))]
    rows=tokens(text,'MoveAudit')
    seq=begins(rows,prefix)
    ok=proc.returncode==0 and not errors and any(seq[i:i+len(wanted)]==list(wanted) for i in range(len(seq)))
    return {'case':name,'ok':ok,'log':log.name,'states':seq,'expectedSubsequence':wanted,'errors':errors[:10]}

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot',type=Path,required=True)
    parser.add_argument('--out',type=Path,required=True)
    args=parser.parse_args()
    out=args.out.resolve();out.mkdir(parents=True,exist_ok=False)
    result=[]
    for alias, (prefix,seq) in CASES.items():
        row=match(args.godot.resolve(),out/alias,alias,prefix,seq);result.append(row);print(row,flush=True)
    (out/'summary.json').write_text(json.dumps(result,indent=2)+'\n')
    raise SystemExit(not all(r['ok'] for r in result))
