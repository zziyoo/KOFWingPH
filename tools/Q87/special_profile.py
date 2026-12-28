"""Independent private-source check for the selected special opening clock.
Does not run or distribute the original engine, archive, animation or sound.
"""
import argparse, json, sys
from pathlib import Path
from hashlib import sha256
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q67'))
sys.path.insert(0,str(ROOT/'tools/Q82'))
from dynamic_helper_ids import ARCHIVE, require, PINS
from opening import generate
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir

def check(archives,engine):
    for name,h in {**PINS,'src/system.go':'cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1'}.items():
        require(sha256((engine/name).read_bytes()).hexdigest()==h,'native source pin')
    raw=generate(archives,engine)
    require(sha256(raw).hexdigest()=='c787c965fc56fcf0d1d45e1bcbfbe64330ce20339eebbaf626707da16adac1bc','Q82 opening product')
    doc=json.loads(raw)
    state=next(s for s in doc['states'] if s['state']==192)
    controls=state['controllers']
    require([c['kind'] for c in controls]==['helper','explod','playsnd','pause','assertspecial','playsnd','changestate'],'actual special state order')
    require(controls[3]['params']=={'time':'120','movetime':'120'},'equal pause time and owner movetime')
    require(controls[0]['params']['pausemovetime']=='2147483647' and controls[0]['params']['supermovetime']=='2147483647','AI helper pause allowance')
    source=next(p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==ARCHIVE)
    states,air,gaps,prov=archive_inputs(source);require(not gaps,'exact original dependency input')
    ir=build_ir(states,air)
    creators=[dict(c['entries']) for s in ir['states'] if s['number']==-2 for c in s['controllers'] if c['type']=='helper' and dict(c['entries']).get('stateno')=='12000']
    require(len(creators)==1 and creators[0]['pausemovetime']=='2147483647' and creators[0]['supermovetime']=='2147483647','command children pause allowance')
    require(controls[1]['params']['pausemovetime']=='99999' and controls[1]['params']['anim']=='193','special effect request')
    durations=next(a['durations'] for a in doc['animations'] if a['action']==192)
    require(len(durations)==19 and sum(durations)==378 and durations[0]==164,'real finite AIR durations')
    require(controls[2]['groups'][0][0]['value']=='=' and controls[2]['all'][0]['args'][1]['value']=='60','sound time gate')
    require(controls[5]['groups'][0][0]['kind']=='legacy-animelem' and controls[5]['groups'][0][0]['args'][0]['value']=='2','legacy element gate')
    print('Q87 source: 7 ordered controllers, 19 AIR elements / 378 ticks, time60 and element2@164, 120/120 pause, both helper allowances and effect request; source pins match')
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True)
    a=p.parse_args();check(a.archives,a.engine)
