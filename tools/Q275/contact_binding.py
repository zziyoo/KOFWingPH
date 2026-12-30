"""Bind an authored physical HitDef to independently compiled body entry.

The binding is narrow: receiver pause must be a source literal; variable
velocity and damage are retained as expressions for the caller, not asserted
to be executed by a full attack host.
"""
from hashlib import sha256
from mugen_importer.contact_ownership_graph import finite_values,canonical
from mugen_importer.ground_body_product import expr,split_values,literal
from compile_body import compile_body

def contact_binding(issuer,receiver,state,entry):
    issuer.check_snapshot();receiver.check_snapshot()
    candidates=issuer.states.get(state,[])
    if len(candidates)!=1:raise ValueError('unproved attacker state')
    matches=[]
    for c in candidates[0]['controllers']:
        if c['type']!='hitdef':continue
        p={}
        for k,v in c['entries']:
            if k.startswith('trigger'):continue
            if k in p:raise ValueError('ambiguous HitDef parameter')
            p[k]=v
        if 'p2stateno' in p and finite_values(p['p2stateno'])==(entry,):
            matches.append((c,p))
    if len(matches)!=1:raise ValueError('nonunique authored receiver contact')
    c,p=matches[0]
    if p.get('p2getp1state','1')!='1':raise ValueError('HitDef does not transfer issuer state ownership')
    pause=split_values(p['pausetime'])
    if len(pause)!=2:raise ValueError('unproved receiver pause')
    ticks=literal(pause[1])
    if type(ticks)!=int or not 0<=ticks<=120:raise ValueError('unsupported receiver pause')
    body=compile_body(issuer,receiver,entry)
    def axes(key):
        return [expr(x) for x in split_values(p[key])]
    return dict(schema='physical-borrow-contact-binding-v1',owner=issuer.archive,receiver=receiver.archive,
        issuerIdentity=issuer.identity(),receiverIdentity=receiver.identity(),origin=state,entry=entry,
        site=dict(file=c['file'],line=c['line']),dispatch='issuer',receiverPause=ticks,
        issuerPause=expr(pause[0]),groundVelocity=axes('ground.velocity'),airVelocity=axes('air.velocity'),
        damage=axes('damage'),getpower=axes('getpower'),givepower=axes('givepower'),
        guardFlag=p.get('guardflag'),hitFlag=p.get('hitflag'),bodySha256=sha256(canonical(body)).hexdigest(),
        hostAdmitted=False)
