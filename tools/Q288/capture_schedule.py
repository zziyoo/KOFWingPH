"""Compile the active, post-capture window up to the next source HitDef.

The capture origin and the eventual common hit-reaction are separate host
boundaries. No native trace or player-supplied movement is a compiler input.
"""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools/Q272'),str(ROOT/'tools/Q273')]
from corpus import canonical,check_engine,load
from compile_body import compile_body
from mugen_importer.ground_body_product import fields,split_values
from mugen_importer.state200 import collision_boxes


def need(ok,msg):
    if not ok:raise ValueError(msg)

def state(bank,n):
    rows=bank.states.get(n,[]);need(len(rows)==1,'ambiguous owner state');return rows[0]

def action(bank,n):
    rows=bank.actions.get(n,[]);need(len(rows)==1,'ambiguous owner AIR');row=rows[0]
    times=[f['time'] for f in row['frames']]
    need(row['loop_start'] is None and all(t>0 for t in times) and all(not f['flip'] for f in row['frames']),'unsupported capture AIR')
    return row,times

def element(times,age):
    return next(i for i in range(len(times)) if age<sum(times[:i+1]))

def local_expr(e,age,times):
    k,v,a=e['kind'],e['value'],e['args']
    at=lambda n:local_expr(a[n],age,times)
    if k=='number':return int(v)
    if k=='symbol' and v in ('time','animtime'):return age if v=='time' else age-sum(times)
    if k=='call' and v=='animelemtime':
        n=at(0);need(1<=n<=len(times),'invalid element reference');return age-sum(times[:n-1])
    if k=='legacy-animelem' and v=='=':
        n=at(0);need(1<=n<=len(times),'invalid legacy element');return age-sum(times[:n-1])==at(1)
    if k=='binary':
        lhs=at(0)
        if v=='&&':return lhs and at(1)
        if v=='||':return lhs or at(1)
        rhs=at(1);ops={'=':lambda:lhs==rhs,'!=':lambda:lhs!=rhs,'>=':lambda:lhs>=rhs,'<=':lambda:lhs<=rhs,'>':lambda:lhs>rhs,'<':lambda:lhs<rhs}
        if v in ops:return ops[v]()
    if k=='interval' and v=='=[]':return at(1)<=at(0)<=at(2)
    raise ValueError('unlinked local capture trigger '+str((k,v)))

def active(all_,groups,age,times):
    return all(local_expr(e,age,times) for e in all_) and any(all(local_expr(e,age,times) for e in g) for g in groups)

def section(bank,label):
    rows=[dict(x['entries']) for x in bank.ir['otherSections'] if x['title']==label]
    need(len(rows)==1,'ambiguous character constants');return rows[0]

def compile_capture(issuer,receiver,entry,owner,borrowed):
    issuer.check_snapshot();receiver.check_snapshot()
    initial=state(issuer,entry)
    hits=[(c,fields(c)[0]) for c in initial['controllers'] if c['type']=='hitdef']
    need(len(hits)==1 and hits[0][1].get('p1stateno')==str(owner) and hits[0][1].get('p2stateno')==str(borrowed), 'unproved source capture handoff')
    for b in (issuer,receiver):
        size=section(b,'size')
        need(size['xscale']==size['yscale']=='1' and not b.ir['sourceInfo'].get('coordinateScopeError'),'unproved capture coordinate scale')
    root=state(issuer,owner);header=dict(root['entries'])
    need(header['velset']=='0,0' and header['type']=='S' and header['physics']=='S' and header['ctrl']=='0','unsupported issuer root')
    row,times=action(issuer,int(header['anim']));victim,victim_times=action(issuer,borrowed)
    body=compile_body(issuer,receiver,borrowed)
    need(body['schema']=='borrowed-body-v2' and body['context']==dict(enemyState=True,screenBound=True),'missing peer body context')
    sites=[(c,*fields(c)) for c in root['controllers']]
    accepted={'posadd','targetbind','hitdef','changestate','pause','nothitby','width','playerpush','playsnd','explod','envshake'}
    need(all(c['type'] in accepted for c,*_ in sites),'unlinked capture controller')
    hit=[(c,p,a,g) for c,p,a,g in sites if c['type']=='hitdef']
    need(len(hit)==1,'ambiguous next strike')
    hit_c,hp,ha,hg=hit[0]
    active_ticks=[t for t in range(sum(times)) if active(ha,hg,t,times)]
    need(len(active_ticks)==1,'unproved one-shot HitDef')
    contact=active_ticks[0]
    need(contact<sum(victim_times) and hp.get('fall')=='1' and hp.get('fall.recover')=='0' and
        hp.get('pausetime')=='0,0' and not set(hp)&{'p1stateno','p2stateno'},'unsupported interrupted capture strike')
    damage,guard=map(int,split_values(hp['damage']));need(damage>0 and guard==0,'unsupported strike payment')
    strikes=collision_boxes(row,1);hurts=collision_boxes(victim,2)
    frames=[]
    for age in range(contact+1):
        ops=[]
        for c,p,all_,groups in sites:
            kind=c['type']
            if kind in ('playsnd','explod','envshake','nothitby','width','playerpush'):continue
            if not active(all_,groups,age,times):continue
            if kind=='posadd':
                need(set(p)<= {'x','y'},'unproved capture position offset');ops.append(dict(kind=kind,line=c['line'],pos=[int(p.get('x',0)),int(p.get('y',0))]))
            elif kind=='targetbind':
                need(set(p)=={'pos'},'unproved TargetBind selector/time');pos=list(map(int,split_values(p['pos'])));need(len(pos)==2,'unsupported bind offset');ops.append(dict(kind=kind,line=c['line'],pos=pos))
            elif kind=='hitdef':ops.append(dict(kind=kind,line=c['line'],damage=damage))
            else:raise ValueError('early release or pause before capture strike')
        frames.append(dict(age=age,ops=ops,strike=strikes[element(times,age)],hurt=hurts[element(victim_times,age)]))
    need(all(any(o['kind']=='targetbind' for o in f['ops']) for f in frames) and frames[-1]['strike'] and frames[-1]['hurt'],'missing bound/contact geometry')
    # Width and push policy preserve a fixed, nonlethal stage. The later
    # pause, ordinary hit reaction and presentation are deliberately outside this window.
    push=[p for c,p,a,g in sites if c['type']=='playerpush']
    need(push==[{'value':'0'}],'unproved capture push policy')
    return dict(schema='source-bound-capture-v1',issuer=issuer.archive,receiver=receiver.archive,entry=entry,owner=owner,
        borrowed=borrowed,sourceBody=sha256(canonical(body)).hexdigest(),contactAge=contact,
        attack=int(section(issuer,'data')['attack']),defense=int(section(receiver,'data')['defence']),frames=frames,
        scope='post-contact origin; one-tick bind; ordinary-hit handoff; fixed stage; root multipliers only')

if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for key in ('issuer','receiver','engine','out'):p.add_argument('--'+key,type=Path,required=True)
    for key in ('entry','owner','borrowed'):p.add_argument('--'+key,type=int,required=True)
    a=p.parse_args();need(not a.out.resolve().is_relative_to(ROOT),'private output only');check_engine(a.engine)
    wire=canonical(compile_capture(load(a.issuer,a.engine),load(a.receiver,a.engine),a.entry,a.owner,a.borrowed))
    with a.out.open('xb') as f:f.write(wire)
    print(sha256(wire).hexdigest())
