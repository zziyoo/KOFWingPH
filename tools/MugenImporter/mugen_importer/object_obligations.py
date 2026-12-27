"""Inventory is not proof of conversion. Presentation gaps stay blocking until rendered."""
import re
from .expressions import parse_expression


_FLAGS={
    'presentation':{'invisible','noshadow','nobardisplay','nofg','nobg','globalnoshadow','nomusic'},
    'input-motion-facing':{'noautoturn','nowalk','nojump','nostand','nocrouch','nokeyctrl'},
    'attack-hit-collision':{'unguardable','noairguard','nostandguard','nocrouchguard','nohitdamage','noguarddamage','noko'},
    'lifecycle':{'intro','roundnotover','timerfreeze','noskips'},
}


def flag_semantics(flag):
    return next((kind for kind,names in _FLAGS.items() if flag in names),'unknown')


def effect_reads(controller):
    """Keep actual selectors when a source observation can affect behavior."""
    result=set()
    for field,raw in controller['entries']:
        if field=='type':continue
        try:expr=parse_expression(raw)
        except ValueError:continue
        pending=[(expr,'own-instance')]
        while pending:
            node,scope=pending.pop()
            if node.kind=='redirect':
                pending.append((node.args[1],'redirected'))
                pending.append((node.args[0],scope))
                continue
            pending.extend((child,scope) for child in node.args)
            if node.kind not in ('call','symbol') or node.value not in ('numexplod','explodvar'):continue
            arg=node.args[0] if node.args else None
            key=int(arg.value) if arg is not None and arg.kind=='number' and arg.value.isdecimal() and len(arg.value)<=9 else None
            result.add((field,node.value,scope,key))
    return sorted(result,key=lambda r:(r[0],r[1],r[2],-1 if r[3] is None else r[3]))


def inventory(states, objects, site):
    """Classify *all* body instructions independently of isolated compiler errors."""
    out={}
    for row in states:
        if row['number'] not in objects:continue
        key=str(row['number'])
        for c in row['controllers']:
            entries=dict(c['entries']);kind=c['type']; category='behavior'
            if kind in ('playsnd','stopsnd','sndpan','envcolor','palfx','afterimage','afterimagetime',
                        'modifyexplod','explod','removeexplod','sprpriority'):
                category='presentation'
            semantics=[]
            if kind=='assertspecial':
                flags=sorted({v.lower() for k,v in c['entries'] if re.fullmatch(r'flag[23]?',k)})
                semantics=[{'flag':flag,'category':flag_semantics(flag)} for flag in flags]
                if flags and all(f['category']=='presentation' for f in semantics):category='presentation'
            elif kind in ('hitby','nothitby','hitoverride','playerpush','attackdist'):
                semantics=[{'category':'attack-hit-collision'}]
            elif kind in ('destroyself','changestate','selfstate'):
                semantics=[{'category':'lifecycle'}]
            elif kind in ('turn','ctrlset','posset','posadd','velset','veladd','velmul'):
                semantics=[{'category':'input-motion-facing'}]
            # Explod counts/times can govern real state and lifetime transitions.
            reads=effect_reads(c)
            if reads:
                category='behavior-depends-on-presentation'
            record={'kind':kind,'role':category,'site':site(c,'type')}
            if semantics:record['semantics']=semantics
            if reads:record['effectReads']=[{'field':f,'operand':op,'scope':scope,'id':n} for f,op,scope,n in reads]
            out.setdefault(key,[]).append(record)
    return out
