"""A source-authored NewKOF selector, not an adapter for native Win/Command/Random."""
from dataclasses import dataclass
import re
from .source_objects import expect

HEADER='newkof.winnerselector.v1'
ROW='newkof.winnerselector.row.v1'
FINISH_KINDS={'Knockout','TimeOver'}


def sections(ir):
    return [row for row in ir['otherSections'] if row['title'].startswith('newkof.winnerselector')]


def integer(raw,row,key,low,high):
    expect(re.fullmatch(r'[0-9]{1,4}',raw) is not None,row,key,'expected literal winner selector integer')
    value=int(raw)
    expect(low<=value<=high,row,key,f'winner selector integer must be in {low}..{high}')
    return value


def branch(raw,row,key):
    expect(re.fullmatch(r'[A-Za-z0-9_-]{1,64}',raw) is not None,row,key,'expected literal winner branch identifier')
    return raw


@dataclass
class Selector:
    wire:dict
    declaration:dict
    row_sites:list

    def branches(self):
        return {self.wire['initialBranch'],*(row['branch'] for row in self.wire['rows'])}


def command(link,row,name,policy):
    expect(re.fullmatch(r'[A-Za-z0-9_. -]{1,64}',name) is not None and name==name.strip(),
           row,'command','winner CMD reference requires a literal ASCII name')
    member=link.original.get('sourceInfo',{}).get('commandMember')
    expect(member in link.original['sourceFiles'],row,'command','winner CMD requires a unique resolved DEF cmd member')
    scoped=[r for r in link.original['otherSections'] if r['file']==member]
    defaults=[r for r in scoped if r['title']=='defaults']
    remaps=[r for r in scoped if r['title']=='remap']
    expect(len(defaults)<=1 and len(remaps)<=1,row,'command','winner CMD member has ambiguous Defaults or Remap')
    if remaps:
        entries=remaps[0]['entries']
        expect(len(dict(entries))==len(entries) and all(k==v for k,v in entries),remaps[0],'remap',
               'winner CMD mapping requires an unambiguous identity Remap')
    matches=[c for c in link.original['commands'] if c['file']==member and
             any(k=='name' and v.strip('"')==name for k,v in c['entries'])]
    expect(len(matches)==1,row,'command','winner CMD reference missing or ambiguous in the DEF cmd member')
    from .winner_outro import fields
    definition=matches[0]
    d=fields(definition,('name','command','time'),('buffer.time',))
    default_ref=None
    buffer=d.get('buffer.time')
    if buffer is None and defaults:
        data=fields(defaults[0],('command.buffer.time',),('command.time',))
        buffer=data['command.buffer.time']
        default_ref=link.site(defaults[0],'command.buffer.time')
    expected={'LightPunch':'A','LightKick':'B','HeavyPunch':'C','HeavyKick':'D'}
    match=re.fullmatch(r'/\$([xyab])',d['command'])
    button=expected.get(policy.get('buttons',{}).get(match[1])) if match else None
    expect(d['name']=='"'+name+'"' and d['time']==buffer=='1' and button is not None,definition,
           'command','winner CMD only supports a proven single /$ attack hold with time=buffer.time=1')
    return button,link.site(definition,'command'),default_ref


def prove(link, winner_decl, policy):
    from .winner_outro import fields
    authored=sections(link.original)
    if not authored:return None
    section=authored[0]
    expect(winner_decl is not None,section,'winnerSelector','selector cannot replace a source-authored winner lifecycle')
    expect(section['title']==HEADER and 2<=len(authored)<=17 and all(r['title']==ROW for r in authored[1:]) and
           all(r['file']==winner_decl['file'] and r['line']>winner_decl['line'] for r in authored),
           section,'winnerSelector','expected one selector and 1..16 ordered rows in the authored winner source member')
    vals=fields(section,('finishkinds','inputopentick','decisiontick','initialbranch'))
    finish=[word.strip() for word in vals['finishkinds'].split(',')]
    expect(len(finish) in (1,2) and len(set(finish))==len(finish) and all(v in FINISH_KINDS for v in finish),
           section,'finishKinds','winner selection requires unique literal Knockout and/or TimeOver finishes')
    begin=integer(vals['inputopentick'],section,'inputopentick',0,118)
    decision=integer(vals['decisiontick'],section,'decisiontick',begin,118)
    initial=branch(vals['initialbranch'],section,'initialbranch')
    rows=[];sites=[]
    for r in authored[1:]:
        native=any(k=='command' for k,_ in r['entries'])
        d=fields(r,('branch','command') if native else ('branch','button','input'),('randommodulo','randomequals'))
        ref=buffer_ref=None
        if native:
            expect(finish==['Knockout'] and begin>=1,r,'command',
                   'winner CMD shortcuts require a Knockout-only selector with a closed input prelude')
            name=re.fullmatch(r'"([^"]{1,64})"',d['command'])
            expect(name is not None,r,'command','winner CMD reference must be a quoted literal name')
            button,ref,buffer_ref=command(link,r,name[1],policy)
            kind='Hold'
        else:
            expect(d['button'] in ('A','B','C','D') and d['input'] in ('Hold','Edge'),r,'input',
                   'winner selection requires a physical A/B/C/D button with explicit Hold or Edge')
            button,kind=d['button'],d['input']
        expect(('randommodulo' in d)==('randomequals' in d),r,'randomModulo',
               'winner idle random predicate requires both literal modulo and equals')
        ready={'branch':branch(d['branch'],r,'branch'),'button':button,'input':kind}
        if native:ready['command']=name[1]
        if 'randommodulo' in d:
            modulo=integer(d['randommodulo'],r,'randommodulo',2,1000)
            equals=integer(d['randomequals'],r,'randomequals',0,modulo-1)
            ready.update(randomModulo=modulo,randomEquals=equals)
        rows.append(ready)
        site=link.site(r,'branch')
        if ref:site['sourceCommand']=ref
        if buffer_ref:site['sourceBufferDefault']=buffer_ref
        sites.append(site)
    # Row order (including repeat conditions) is observable for short-circuit
    # evaluation and RNG consumption. Never deduplicate or prioritize rows.
    return Selector({'finishKinds':finish,'inputOpenTick':begin,'decisionTick':decision,
                     'initialBranch':initial,'rows':rows},link.site(section,'decisiontick'),sites)
