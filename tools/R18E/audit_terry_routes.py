"""Read only; compare every human root route in the pinned Terry CMD to the two player profiles."""
import argparse
import json
from pathlib import Path
import re
import sys
import zipfile

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'R18C'))
from build_charges import ROOT,ZIP_SHA,read_json,read_terry_archive,move_scope,normalized,require,script_sections,unique

MODE_VALUES={'var(10)=0':(0,),'var(10)=1':(1,),'var(10)=2':(2,),
             'var(10)=0||var(10)=2':(0,2),'var(10)=1||var(10)=2':(1,2)}
# The current project deliberately retains its earlier shared super command layout, rather
# than replacing High Angle in mode 2 or introducing the EX secondary system.
EXPECTED={0:{1000,1010,1100,1110,1200,1210,1300,1310,1400,1410,1500,1510,3000,3010,3050,3100,3110,3150,3250},
          1:{1050,1060,1100,1110,1200,1210,1300,1310,1600,1610,1700,3000,3010,3050,3300,3350},
          2:{1050,1060,1100,1110,1300,1310,1450,1460,1550,1560,3000,3010,3050,3200,3250}}
EXCLUDED={160:'taunt: no current Start combat action',110:'source EX forward step, not in active system',
          720:'source EX evade, not in active system',760:'source EX charge, not in active system'}
SYSTEM_RULES={20:'walk',40:'jump',100:'running',105:'backdash',120:'guard'}
SPECIAL_HELD={'a':'B','b':'D','x':'A','y':'C','a+b':'B+D','x+y':'A+C'}

def notation(expr):
    directions={'b':'4','db':'1','d':'2','df':'3','f':'6','u':'8'}
    toks=expr.casefold().replace(' ','').removeprefix('~').split(',')
    if re.fullmatch(r'30\$d,u,[xy]',','.join(toks)):
        return 'hold2(30),8+'+SPECIAL_HELD[toks[-1]]
    # CMD case distinguishes back direction B from lowercase heavy-kick b.
    if len(toks)>1 and toks[-1] in SPECIAL_HELD and all(t in directions for t in toks[:-1]):
        return ''.join(directions[t] for t in toks[:-1])+'+'+SPECIAL_HELD[toks[-1]]
    return expr

def resolved(number,mode):
    if number.startswith('1400+') or number.startswith('1410+'):
        require(number in ('1400+((var(10)=2)*50)','1410+((var(10)=2)*50)'),'unexpected Power Dunk branch')
        return int(number[:4])+(50 if mode==2 else 0)
    return int(number)

def build(root=ROOT):
    source=root/'local-mugen/terry.zip'
    digest,files,content=read_terry_archive(source)
    require(digest==ZIP_SHA,'unreviewed Terry source')
    sections=script_sections(content['cmd'])
    _,raw=move_scope(sections,-1)
    human=[]
    for r in raw:
        gates=list(map(normalized,r.values('triggerall')))
        if normalized(r.one('type',''))!='changestate' or 'var(59)!=1' not in gates:
            continue
        number=normalized(r.one('value'))
        mode=next((v for v in gates if v.startswith('var(10)=')),None)
        eligible=(0,1,2) if mode is None else MODE_VALUES[mode]
        resolved_states={m:resolved(number,m) for m in eligible}
        entries=[]
        for term in r.values('triggerall'):
            m=re.match(r'^command\s*=\s*("[^"]+")',term,re.I)
            if not m:continue
            name=m.group(1)
            entries += [{'line':c.line,'input':notation(c.one('command')),'ticks':int(c.one('time','0')) or None}
                        for c in sections if c.title=='command' and c.one('name','')==name]
        human.append({'line':r.line,'sourceStates':resolved_states,'input':entries,'modeGate':mode,
                      'secondaryGate':next((g for g in gates if g.startswith('var(9)=')),None),
                      'arrangeMoves':'helper(40000),var(3)=1' in gates,'nonAir':'statetype!=a' in gates,
                      'sourceSpecificBranches':[x for key in ('trigger4','trigger5') for x in r.values(key)
                                               if re.match(r'^stateno\s*=\s*(?:1500|1510|1601|1611)\b',x)]})
    by_mode={m:{row['sourceStates'][m] for row in human if m in row['sourceStates'] and row['sourceStates'][m]>=1000}
             for m in range(3)}
    require(by_mode==EXPECTED,'source human move coverage changed')
    with zipfile.ZipFile(source) as z:
        def get(name): return z.read(unique((n for n in z.namelist() if Path(n).name==name),name))
        intro=script_sections(get('Helper.cns'));config=script_sections(get('Config.cns'))
        _,choices=move_scope(intro,7600);_,settings=move_scope(config,40000)
        select=[]
        for c in choices:
            if normalized(c.one('type',''))=='parentvarset' and c.values('var(10)'):
                select.append({'line':c.line,'value':c.one('var(10)'),'trigger1':c.values('trigger1')})
        arrange=unique((c for c in settings if c.values('var(3)')),'source arrange setting')
        require(arrange.one('var(3)')=='1' and any(c['value']=='2' for c in select) and
                any(c['value']=='1' for c in select),'source mode select changed')
    reports={}
    file_modes=('default','mode2')
    for mode,tag in zip((0,2),file_modes,strict=True):
        p=root/f'data/characters/terry98-mvp-d-{tag}/{tag}.fighter.json'
        f=read_json(p)
        ids={m['moveId']:m for m in f['moves']}
        direct={c['commandId']:c for c in f['commands']}
        state_ids={}
        for m in ids.values():
            match=re.search(r'\d+',m['moveId'])
            if match: state_ids.setdefault(int(match.group()),[]).append(m)
        def routes(state):
            rows=[]
            for move in state_ids.get(state,[]):
                if move.get('isFollowUp'):continue
                for command in (move['commandId'],*move.get('maxModeCommandIds',[])):
                    if command in direct:
                        c=direct[command];row=(command,c['directions'],c['buttons'])
                        if row not in rows:rows.append(row)
            return rows
        policy={state:routes(state) for state in sorted(by_mode[mode])}
        missing=[s for s,v in policy.items() if not v]
        require(not missing,f'{tag}: missing one or more human-source special/super bodies: {missing}')
        prime={state:routes(state) for state in sorted(by_mode[1]-by_mode[0]-by_mode[2])}
        require(not any(prime.values()),'original mode 1 only route leaked')
        report={str(s):{'status': reason if s in EXCLUDED else 'implemented battle system',
                        'routes':routes(s)} for s,reason in (SYSTEM_RULES|EXCLUDED).items()}
        body={s for s in state_ids if s>=1000 and routes(s)}
        reports[tag]={'sourceRootMode':mode,'supportedSourceBodyCount':len(policy),'sourceCombatMapped':policy,
                     'existingExtrasOutsideSourceMode':sorted(body-by_mode[mode]),
                     'missingCombatBodies':missing,'systemRoutes':report}
    return {'sourceSha256':digest,'cmdSha256':files['cmd']['sha256'],'modeSelectors':select,
            'arrangeMovesDefault':{'line':arrange.line,'value':1},'humanRoutes':human,
            'sourceMode1Only':sorted(by_mode[1]-by_mode[0]-by_mode[2]),'profiles':reports}

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--out',type=Path,required=True);args=p.parse_args()
    report=build()
    args.out.parent.mkdir(parents=True,exist_ok=True)
    args.out.write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n')
    print('human CMD rows:',len(report['humanRoutes']))
    for m,r in report['profiles'].items():print(m,r['supportedSourceBodyCount'],r['missingCombatBodies'],r['existingExtrasOutsideSourceMode'])
