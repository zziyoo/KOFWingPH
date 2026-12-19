"""Link a unique source button hold. Live and post-KO readers have different clock proofs."""
import re
from .source_objects import expect


def exact_fields(row,required,optional):
    entries=row['entries'];data=dict(entries)
    expect(len(entries)==len(data) and set(required)<=set(data)<=set(required)|set(optional),
           row,'command','missing, duplicate or unsupported source CMD field')
    return data


def resolve_hold(link,row,name,policy,*,live_unbuffered=False):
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
    required=('name','command','time')
    if live_unbuffered:required+=('buffer.hitpause','buffer.pauseend')
    d=exact_fields(definition,required,('buffer.time',))
    if live_unbuffered:
        expect(d['buffer.hitpause']==d['buffer.pauseend']=='0',definition,'command',
               'live root hold requires explicit buffer.hitpause=0 and buffer.pauseend=0')
    default_ref=None
    buffer=d.get('buffer.time')
    if buffer is None and defaults:
        data=exact_fields(defaults[0],('command.buffer.time',),('command.time',))
        buffer=data['command.buffer.time']
        default_ref=link.site(defaults[0],'command.buffer.time')
    expected={'LightPunch':'A','LightKick':'B','HeavyPunch':'C','HeavyKick':'D'}
    match=re.fullmatch(r'/\$([xyab])',d['command'])
    button=expected.get(policy.get('buttons',{}).get(match[1])) if match else None
    expect(d['name']=='"'+name+'"' and d['time']==buffer=='1' and button is not None,definition,
           'command','source CMD only supports a proven single /$ attack hold with time=buffer.time=1')
    return button,link.site(definition,'command'),default_ref
