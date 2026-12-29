"""Review native command-helper zero-initialization / scheduling premises from private authored source."""
from pathlib import Path
import sys,json,re
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import digest,PINS,wire

def check(archive,engine,opening,body):
    src,air,gaps,meta=archive_inputs(archive,act_request='1')
    assert not gaps and meta['zipSha256']=='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
    ir=build_ir(src,air)
    assert sorted(x['number'] for x in ir['states'] if x['number']<0)==[-3,-2,-1]
    for path,pin in PINS.items():assert digest((engine/path).read_bytes())==pin
    raw=opening.read_bytes();assert digest(raw)=='1102cdeafaa905b679f0d5cbd1b0cd7fe703e4a80c40c847a326b037b2d0fc14'
    data=json.loads(raw);mode=body.read_bytes()
    assert digest(mode)=='c2ed5d7b4189afeda31dcac0eb80f1cc4c431af180c45706ae66a66b3e23e3ab'
    helper=next(x for x in ir['states'] if x['number']==99999)
    assert len(helper['controllers'])==88
    assert helper['controllers'][0]['type']=='selfstate' and ('trigger1','!ishelper') in helper['controllers'][0]['entries']
    assert not any(c['type']=='helper' or c['type'].startswith('parentvar') for c in helper['controllers'])
    detector=next(x for x in ir['states'] if x['number']==30000)
    assert not any(c['type']=='helper' or c['type'].startswith('parentvar') for c in detector['controllers'])
    assert all(not any('parentvar' in k.lower() or 'parent,var' in v.lower().replace(' ','') and ':=' in v for k,v in c['entries']) for c in detector['controllers'])
    minus=next(x for x in data['negative'] if x['state']==-1)['rows']
    def nothelper(e):return e['kind']=='unary' and e['value']=='!' and e['args'][0]['value']=='ishelper'
    def ai(e):return e['kind']=='binary' and e['value']=='=' and e['args'][0]['kind']=='call' and e['args'][0]['value']=='var' and e['args'][0]['args'][0]['value']=='59' and e['args'][1]['value']=='1'
    for r in minus:
        if r['kind']=='helper' and r['site']!=86:
            assert all(any(nothelper(e) for e in g) for g in r['groups'])
        if r['kind'] in ('changestate','selfstate') and r['site'] not in (91,92,93,94):
            assert any(nothelper(e) or ai(e) for e in r['all'])
    assert [dict(minus[i]['params'])['value'] for i in (91,92,93,94)]==['30000','30100','30200','30250']
    assert all(any(nothelper(e) for e in group) for group in minus[95]['groups'])
    # The original pinned native source executes -2/-3 only on player type
    # or the matching control index. Normal helpers start with all three
    # disabled; explicit scalar keyctrl=1 enables only level zero.
    char=(engine/'src/char.go').read_text()
    byte=(engine/'src/bytecode.go').read_text()
    for fragment in ['c.helperType = 1','c.keyctrl = [4]bool{false, false, false, true}',
                     'c.initCnsVar()', 'c.cnsvar = make(map[int32]int32)',
                     'return c.helperIndex == 0 || c.helperType == 2',
                     'c.isPlayerType() || c.keyctrl[2]','c.isPlayerType() || c.keyctrl[1]',
                     'c.ss.sb.playerNo == c.playerNo && c.keyctrl[0]',
                     'c.cmd[0].Buffer = NewInputBuffer()','c.cmd[i].CopyList(sys.chars[c.playerNo][0].cmd[i])']:
        assert fragment in char,fragment
    assert 'h.keyctrl[m-1] = true' in byte
    return {'archive':meta['zipSha256'],'rootAuthority':digest(raw),'helperAuthority':digest(mode),'native':PINS,
            'negativeStates':[-3,-2,-1],'creatorKeyControl':1,'helperState':99999,'helperRows':88,
            'detectorState':30000,'detectorRows':len(detector['controllers']),
            'scope':'normal human helper, prior physical input cannot trigger integer latch setters; no raw higher-slot observation'}
if __name__=='__main__':
    a,e,o,b,out=map(Path,sys.argv[1:]);v=wire(check(a,e,o,b));assert not out.exists();out.write_bytes(v);out.chmod(0o600);print(digest(v))
