"""Link unique named button commands. Live edge, live hold and post-KO hold use separate proofs."""
import re
from .source_objects import expect


def exact_fields(row,required,optional):
    entries=row['entries'];data=dict(entries)
    expect(len(entries)==len(data) and set(required)<=set(data)<=set(required)|set(optional),
           row,'command','missing, duplicate or unsupported source CMD field')
    return data


def _resolve(link,row,name,policy,*,live=False):
    expect(re.fullmatch(r'[A-Za-z0-9_. -]{1,64}',name) is not None and name==name.strip(),
           row,'command','source CMD reference requires a literal ASCII name')
    member=link.original.get('sourceInfo',{}).get('commandMember')
    expect(member in link.original['sourceFiles'],row,'command','source CMD requires a unique resolved DEF cmd member')
    scoped=[r for r in link.original['otherSections'] if r['file']==member]
    defaults=[r for r in scoped if r['title']=='defaults']
    remaps=[r for r in scoped if r['title']=='remap']
    expect(len(defaults)<=1 and len(remaps)<=1,row,'command','source CMD member has ambiguous Defaults or Remap')
    if remaps:
        entries=remaps[0]['entries']
        expect(len(dict(entries))==len(entries) and all(k==v for k,v in entries),remaps[0],'remap',
               'source CMD mapping requires an unambiguous identity Remap')
    matches=[c for c in link.original['commands'] if c['file']==member and
             any(k=='name' and v.strip('"')==name for k,v in c['entries'])]
    expect(len(matches)==1,row,'command','source CMD reference missing or ambiguous in the DEF cmd member')
    definition=matches[0]
    edge=live and re.fullmatch('[xyab]',dict(definition['entries']).get('command','')) is not None
    switches=('buffer.hitpause','buffer.pauseend')
    required=('name','command','time')+(switches if live and not edge else ())
    d=exact_fields(definition,required,('buffer.time',)+(switches if edge else ()))
    default_ref=None
    buffer=d.get('buffer.time')
    data={}
    if edge and defaults:
        data=exact_fields(defaults[0],(),('command.buffer.time','command.time',*['command.'+k for k in switches]))
    if buffer is None and defaults:
        if not edge:data=exact_fields(defaults[0],('command.buffer.time',),('command.time',))
        if 'command.buffer.time' in data:
            buffer=data['command.buffer.time']
            default_ref=link.site(defaults[0],'command.buffer.time')
    if live and not edge:
        expect(d['buffer.hitpause']==d['buffer.pauseend']=='0',definition,'command',
               'live hold requires explicit buffer.hitpause=0 and buffer.pauseend=0')
    clock=None
    if edge:
        effective=[d.get(k,data.get('command.'+k,'1')) for k in switches]
        expect(all(v in ('0','1') for v in effective) and
               all(data.get('command.'+k,'0') in ('0','1') for k in switches),
               definition,'command','clock switches must be unambiguous literal booleans')
        flags=int(effective[0])+2*int(effective[1])
        if flags:
            info=link.original['sourceInfo']; hp=info.get('sourceCommandHitPause')
            expect(info.get('mugenversion') in ('1.0','1.1') and hp in ('0','1'),definition,'command',
                   'source clock needs explicit 1.x owner and input.pauseonhitpause from DEF CNS; external common constants not assumed')
            clock=(flags,int(hp))
    expected={'LightPunch':'A','LightKick':'B','HeavyPunch':'C','HeavyKick':'D'}
    ref=link.site(definition,'command')
    if live and re.fullmatch('[xyab]',d['command']):
        button=expected.get(policy.get('buttons',{}).get(d['command']))
        expect(d['name']=='"'+name+'"' and d['time']=='1' and button is not None and
               isinstance(buffer,str) and re.fullmatch('[1-7]',buffer),definition,'command',
               'root press requires an exact mapped attack, time=1 and buffer.time 1..7 on the proved sample clock')
        return ('rootclockedge' if clock else 'rootedge'),button,int(buffer),ref,default_ref,clock
    match=re.fullmatch(r'/\$([xyab])',d['command'])
    button=expected.get(policy.get('buttons',{}).get(match[1])) if match else None
    expect(d['name']=='"'+name+'"' and d['time']==buffer=='1' and button is not None,definition,
           'command',('live root CMD requires a single /$ attack hold at time=buffer.time=1 or a bare mapped press at time=1, buffer.time=1..7'
                      if live else 'winner CMD requires a single /$ attack hold with time=buffer.time=1'))
    return 'rootheld',button,1,ref,default_ref,None

def resolve_live(link,row,name,policy):
    return _resolve(link,row,name,policy,live=True)

def resolve_hold(link,row,name,policy):
    _,button,_,ref,default,_=_resolve(link,row,name,policy)
    return button,ref,default
