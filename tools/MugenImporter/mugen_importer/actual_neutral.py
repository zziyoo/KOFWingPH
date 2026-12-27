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
from .state200 import collision_boxes,read_sections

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
    # A horizontal-only driver from the actual CMD inventory. Every
    # definition is classified, not merely the two desired command names.
    # Commands needing a button or vertical input cannot arise from this
    # fresh, permanently horizontal history. Double-taps are explicitly
    # rejected by the host; they are not silently omitted.
    require(sources.native_common.horizontal_input_source=='8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37',
            'missing pinned native horizontal input clock')
    require(not any(x.title in ('defaults','remap') for x in read_sections(sources[info['commandMember']])),
            'unproved command remap/default parameters')
    command_rows=[]
    for c in ir['commands']:
        d=dict(c['entries'])
        require(len(d)==len(c['entries']) and set(d)<={'name','command','time'},'unproved CMD settings')
        name=d['name'].strip('"');terms=[x.strip() for x in d['command'].split(',')]
        require(terms and all(re.fullmatch(r'[/~$]*[FBUD]{1,2}|[/~$]*[abcxyzs](?:\+[abcxyzs])*',t) for t in terms),'unproved CMD token')
        if any(re.search(r'[abcxyzs]',t) for t in terms):kind='button'
        elif any(re.search(r'[UD]',t) for t in terms):kind='vertical'
        elif terms==['/$F'] and name=='holdfwd':kind='hold-forward'
        elif terms==['/$B'] and name=='holdback':kind='hold-back'
        elif terms==['F','F']:kind='double-forward'
        elif terms==['B','B']:kind='double-back'
        else:raise ValueError('unknown horizontal-only command')
        time=d.get('time')
        if kind.startswith(('hold-','double-')):
            require(time is not None and re.fullmatch(r'[0-9]{1,3}',time) is not None and 1<=int(time)<=120,'unproved horizontal CMD window')
            if kind.startswith('hold-'):require(time=='1','unproved hold recognition time')
        command_rows.append(dict(name=name,kind=kind,time=int(time) if time is not None else None,
            file=c['file'],line=c['line'],sha256=ir['sourceFiles'][c['file']]))
    owner=info['characterCnsMember']
    def field(table,key,default=None):
        rows=[x for x in ir['otherSections'] if x['title']==table and x['file']==owner]
        require(len(rows)==1,'unproved carrier source table')
        vals=[v for k,v in rows[0]['entries'] if k==key]
        require(len(vals)<=1 and (vals or default is not None),'missing carrier source constant')
        value=vals[0] if vals else str(default)
        require(re.fullmatch(r'[0-9]{1,5}',value) is not None,'unproved carrier scalar')
        return int(value)
    carrier=dict(life=field('data','life'),power=field('data','power',3000),front=field('size','ground.front'),back=field('size','ground.back'),
        file=owner,sha256=ir['sourceFiles'][owner])
    require(1<=carrier['life']<=10000 and carrier['power']==3000 and 1<=carrier['front']<=40 and 1<=carrier['back']<=40,'carrier scope')
    walk=walk_program(sources.native_common,lib,ir,require,PIN[FILE])
    require(set(walk['constants'])=={'velocity.walk.back.x','velocity.walk.fwd.x','movement.stand.friction'},'walk constants')
    return dict(format=1,archiveSha256=provenance['zipSha256'],definitionSha256=provenance['definitionSha256'],
        charSha256=PIN['src/char.go'],compilerSha256=PIN['src/compiler.go'],bytecodeSha256=sources.native_common.guard_bytecode,
        version=info['mugenversion'],localcoord=[320,240],airSha256=sources.native_common.air,commands=sorted(set(names)),
        states=rows,walk=walk,horizontalInput=dict(inputSha256=sources.native_common.horizontal_input_source,commands=command_rows,carrier=carrier),dependencyClosed=False,finalLinked=False)
