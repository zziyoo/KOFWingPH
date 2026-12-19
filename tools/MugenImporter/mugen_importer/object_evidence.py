"""Read-only provenance of literal Helper(id),[f]var(slot) reads in a source IR.

This inventory never grants dependency closure or substitutes a numeric value. The
reported writer/creator sets are syntactic evidence, not reachability or ownership
proofs. ParentVar*, global writes, object multiplicity, state changes and native
clock/facing remain runtime questions. Source inputs, not Terry-specific IDs,
determine every record.
"""
from collections import defaultdict
import re

_STRING=re.compile(r'"[^"\r\n]*"')
_READ=re.compile(r'\bhelper\s*\(\s*(\d+)\s*\)\s*,\s*(f?var)\s*\(\s*(\d+)\s*\)',re.I)
_WRITE=re.compile(r'(f?var)\s*\(\s*(\d+)\s*\)',re.I)
_OBJECT_CONTROLS={'turn','posset','posadd','selfstate','changestate','destroyself','parentvarset','parentvaradd',
                  'varrangeset','varrandom','targetstate','helper','velset','veladd','velmul','hitby','nothitby',
                  'assertspecial','bindtoparent','bindtoroot','bindtotarget'}

def literal(value):
    value=value.strip()
    return int(value) if value.isascii() and value.isdigit() and len(value)<=10 else None

def site(c,state):
    return dict(state=state,file=c['file'],line=c['line'],type=c['type'])

def locations(text):
    # The legacy IR counts Unicode splitlines(), including U+0085, which is
    # common when an old multi-byte archive is losslessly decoded as Latin-1.
    # Source editors count CR/LF. Keep both rather than silently changing IR.
    physical=1
    physical_by_ir={}
    fields={}
    anchor=None
    for index,raw in enumerate(text.splitlines(keepends=True),1):
        physical_by_ir[index]=physical
        line=raw.partition(';')[0].strip()
        if line.startswith('['):
            anchor=index
            fields[anchor]=[]
        elif anchor and '=' in line:
            fields[anchor].append(physical)
        if raw.endswith(('\r','\n')):physical+=1
    return physical_by_ir,fields

def collect(ir,sources):
    by_state=defaultdict(list);creators=defaultdict(list);unresolved=[];reads=[];wanted=defaultdict(set)
    loc={}
    for state in ir['states']:
        num=state['number'];by_state[num].append(state)
        for c in state['controllers']:
            fields=dict(c['entries']);target=literal(fields.get('value','')) if c['type']=='changestate' else None
            if c['type']=='helper':
                # A missing/indirect ID is not proof of absence of an object. Retain that uncertainty.
                obj=literal(fields.get('id',''))
                create=dict(**site(c,num),target=literal(fields.get('stateno','')),fields={
                    k:v for k,v in c['entries'] if k in ('id','stateno','keyctrl','pausemovetime','supermovetime',
                                                         'helpertype','postype','pos','ignorehitpause')},
                    conditions=[[k,v] for k,v in c['entries'] if k.startswith('trigger')])
                (unresolved if obj is None else creators[obj]).append(create)
            for entry_index,(key,value) in enumerate(c['entries']):
                if key=='type':continue
                # A HitDef pause/damage tuple does not necessarily have a single
                # expression AST; literal redirects inside its members still matter.
                for ref in _READ.finditer(_STRING.sub('',value)):
                    obj=literal(ref[1]);slot=literal(ref[3])
                    if obj is None or slot is None:continue
                    bank=ref[2].lower();wanted[obj].add((bank,slot))
                    if c['file'] not in loc:loc[c['file']]=locations(sources[c['file']])
                    anchors,fields=loc[c['file']]
                    reads.append(dict(**site(c,num),target=target,field=key,helperId=obj,bank=bank,slot=slot,
                                      sourceControllerLine=anchors[c['line']],sourceFieldLine=fields[c['line']][entry_index]))
    objects=[]
    for obj,slots in sorted(wanted.items()):
        sites=creators[obj];issues=[];bodies=[]
        if not sites:issues.append('no-literal-creator')
        if len(sites)>1:issues.append('multiple-creator-sites')
        if unresolved:issues.append('dynamic-creator-id')
        if any(s['target'] is None for s in sites):issues.append('dynamic-provider-state')
        for target in sorted({s['target'] for s in sites if s['target'] is not None}):
            states=by_state[target]
            if len(states)!=1:
                issues.append(('ambiguous' if states else 'missing')+'-provider-state:'+str(target))
            for s in states:
                writes=[];lifecycle=[]
                for c in s['controllers']:
                    where=site(c,target);fields=dict(c['entries'])
                    modifiers={k:v for k,v in c['entries'] if k in ('persistent','ignorehitpause')}
                    conditions=[[k,v] for k,v in c['entries'] if k.startswith('trigger')]
                    if c['type'] in _OBJECT_CONTROLS:
                        lifecycle.append(dict(**where,conditions=conditions,modifiers=modifiers))
                    if c['type'] not in ('varset','varadd'):continue
                    for key,value in c['entries']:
                        m=_WRITE.fullmatch(key)
                        if m:
                            bank,slot=m[1].lower(),literal(m[2])
                        elif key in ('v','fv'):
                            bank,slot=('var' if key=='v' else 'fvar'),literal(value)
                            if slot is None:
                                issues.append('dynamic-slot-writer:'+str(target))
                            value=fields.get('value')
                        else:continue
                        if (bank,slot) in slots:
                            writes.append(dict(**where,bank=bank,slot=slot,value=value,conditions=conditions,
                                               modifiers=modifiers))
                bodies.append(dict(state=target,file=s['file'],line=s['line'],writes=writes,lifecycle=lifecycle))
        objects.append(dict(id=obj,creators=sites,bodies=bodies,issues=list(dict.fromkeys(issues))))
    result=dict(format=1,scope='literal-helper-variable-read-provenance-only',runtimeVerified=False,
                reads=reads,objects=objects,unresolvedCreators=unresolved)
    from .object_latch import project
    result['latchProjections']=project(ir,result) if reads else []
    return result
