"""Source-owned isolated standing/walk executor material.
No gameplay publication or full native compilation claim: opaque triggers
remain blocked if their ordered native trigger group reaches them.
"""
from hashlib import sha256
import re
from .common_states import compile_library,require,PIN,FILE
from .common_walk import program as walk_program
from .source_ir import build_ir
from .expressions import parse_expression,ExpressionError
from .state200 import collision_boxes

def compile_neutral(sources,air,provenance):
    ir=build_ir(sources,air);info=ir['sourceInfo']
    lib=compile_library(sources,air,ir,standing_only=True)
    require(lib is not None and 20 in lib['selected'] and 0 not in lib['selected'],'actual authored standing and public walk')
    require(not info.get('coordinateScopeError') and 'localcoord' not in info and 'ikemenversion' not in info and
            re.fullmatch(r'\d{2},\d{2},\d{4}[a-z]?',info.get('mugenversion',''),re.I) is not None,
            'explicit legacy date and default 320x240 scope')
    require(not any(s['number']==-4 for s in ir['states']),'unproved earlier global state')
    require(sources.native_common.guard_bytecode is not None,'native trigger bytecode proof')
    rows=[]
    for n in (-3,-2,-1,0):
        found=[s for s in ir['states'] if s['number']==n]
        require(len(found)==1,'unique source neutral/global body')
        row=found[0];head=dict(row['entries'])
        if n==0:
            require(len(head)==len(row['entries']) and set(head)<={'type','movetype','physics','sprpriority'} and
                    head.get('type')=='S' and head.get('movetype','I')=='I' and head.get('physics')=='S' and
                    head.get('sprpriority','0')=='0','unsupported authored stand header')
        controllers=[]
        for c in row['controllers']:
            all_=[];groups={};fields={}
            for k,v in c['entries']:
                if k.startswith('trigger'):
                    try:e=parse_expression(v).document()
                    except ExpressionError:
                        # Never assume unsupported expression false. Preserve its
                        # existence, order and digest; refuse when actually reached.
                        e={'kind':'opaque','value':sha256(v.encode()).hexdigest(),'args':[]}
                    if k=='triggerall':all_.append(e)
                    else:
                        require(re.fullmatch(r'trigger[1-9][0-9]*',k) is not None,'unsupported trigger')
                        groups.setdefault(int(k[7:]),[]).append(e)
                else:
                    require(k not in fields,'duplicate native controller field');fields[k]=v
            require(groups and sorted(groups)==list(range(1,len(groups)+1)),'noncontiguous source trigger groups')
            require(fields.get('persistent','1') in ('0','1') and fields.get('ignorehitpause','0') in ('0','1'),'unproved global controller modifiers')
            kind=c['type'];effect=None
            def number(v):
                require(re.fullmatch(r'-?\d{1,7}',v) is not None,'expected literal effect')
                return int(v)
            common={'type','persistent','ignorehitpause'}
            if kind=='varset':
                keys=set(fields)-common
                if keys=={'v','value'}:slot,val=number(fields['v']),number(fields['value'])
                elif len(keys)==1 and re.fullmatch(r'var\([0-9]{1,2}\)',next(iter(keys))):
                    k=next(iter(keys));slot,val=int(k[4:-1]),number(fields[k])
                else:raise ValueError('unproved own variable write')
                require(0<=slot<60,'own integer slot')
                effect={'slot':slot,'value':val}
            elif kind in ('changeanim','changestate') and set(fields)-common=={'value'}:
                if re.fullmatch(r'\d{1,7}',fields['value']):effect={'value':number(fields['value'])}
            elif kind=='velset' and set(fields)-common in ({'x'},{'y'},{'x','y'}):
                effect={k:number(fields[k]) for k in ('x','y') if k in fields}
                require(all(v==0 for v in effect.values()),'only exact zero authored velocity writes')
            if n==0:require(effect is not None and kind in ('changeanim','changestate','velset'),'unproved stand controller')
            controllers.append(dict(file=c['file'],line=c['line'],sha256=ir['sourceFiles'][c['file']],kind=kind,
                all=all_,groups=[groups[i] for i in sorted(groups)],effect=effect,
                persistent=int(fields.get('persistent','1')),ignoreHitPause=fields.get('ignorehitpause','0')=='1'))
        rows.append(dict(state=n,line=row['line'],file=row['file'],sha256=ir['sourceFiles'][row['file']],controllers=controllers))
    names=[]
    for c in ir['commands']:
        ns=[v.strip('"') for k,v in c['entries'] if k=='name']
        require(len(ns)==1 and ns[0],'literal source command name')
        names.extend(ns)
    walk=walk_program(sources.native_common,lib,ir,require,PIN[FILE])
    require(set(walk['constants'])=={'velocity.walk.back.x','velocity.walk.fwd.x','movement.stand.friction'},'walk constants')
    return dict(format=1,archiveSha256=provenance['zipSha256'],definitionSha256=provenance['definitionSha256'],
        charSha256=PIN['src/char.go'],compilerSha256=PIN['src/compiler.go'],bytecodeSha256=sources.native_common.guard_bytecode,
        version=info['mugenversion'],localcoord=[320,240],airSha256=sources.native_common.air,commands=sorted(set(names)),
        states=rows,walk=walk,dependencyClosed=False,finalLinked=False)
