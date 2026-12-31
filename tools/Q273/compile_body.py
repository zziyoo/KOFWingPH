"""Compile bounded borrowed receiver bodies; private products only."""
from collections import deque
from mugen_importer.contact_ownership_graph import finite_values
from mugen_importer.ground_body_product import fields, expr, split_values

def need(ok, msg):
    if not ok: raise ValueError(msg)

OPS={'velset':{'x','y'},'veladd':{'x','y'},'velmul':{'x','y'},
     'posset':{'x','y'},'changeanim2':{'value'},'changeanim':{'value'},
     'changestate':{'value'},'selfstate':{'value','ctrl'},'nothitby':{'value','time'},
     'makedust':{'spacing'},'screenbound':{'value','movecamera'}}
SYMBOLS={'time','animtime','pos x','pos y','vel x','vel y','alive','facing','hitshakeover'}
def checked(e,*,allow_peer=False):
    k,v,a=e['kind'],e['value'],e['args']
    ok=(k=='number' and not a or k=='symbol' and v in SYMBOLS and not a
        or k=='unary' and v in ('-','+','!') and len(a)==1
        or k=='binary' and v in ('=','!=','<','<=','>','>=','&&','||','+','-','*') and len(a)==2
        or k=='legacy-animelem' and v in ('=','!=','<','<=','>','>=') and len(a)==2
        or k=='call' and v=='ifelse' and len(a)==3)
    if k=='redirect':
        need(allow_peer and len(a)==2 and a[0]==dict(kind='symbol',value='enemy',args=[]) and
             a[1]==dict(kind='symbol',value='stateno',args=[]),'unsupported borrowed peer expression')
        return e
    if k=='call' and v=='gethitvar' and len(a)==1 and a[0]['kind']=='symbol' and a[0]['value']=='xvel':
        return e
    need(ok,'unsupported borrowed expression: '+str((k,v)))
    for child in a:checked(child,allow_peer=allow_peer)
    return e

def compile_body(issuer,receiver,entry,prior_actions=()):
    issuer.check_snapshot();receiver.check_snapshot()
    states={};tracks={};returns=set();pending=deque([entry]);uses_peer=False;uses_screen=False
    def peer_expression(e):
        return e['kind']=='redirect' or any(peer_expression(c) for c in e['args'])
    def track(bank,owner,n):
        key=(owner,n)
        if key in tracks:return
        r=bank.animation_ref(n,owner,receiver,'receiver')
        need(r['status']=='resolved','unresolved borrowed AIR/sprite')
        row=bank.actions[n][0]
        durations=[f['time'] for f in row['frames']]
        need(row['loop_start'] is None and durations and all(0<t<=600 for t in durations[:-1]) and
             (durations[-1]==-1 or 0<durations[-1]<=600),'unsupported AIR clock')
        tracks[key]=dict(owner=owner,action=n,durations=durations)
    for n in prior_actions:track(receiver,'receiver',n)
    while pending:
        n=pending.popleft()
        if n in states:continue
        need(len(states)<32 and len(issuer.states.get(n,[]))==1,'unresolved borrowed state')
        s=issuer.states[n][0]; h=dict(s['entries'])
        need(len(h)==len(s['entries']) and set(h)<= {'type','movetype','physics','velset','ctrl'} and
             h.get('movetype')=='H' and h.get('physics')=='N' and h.get('type') in ('A','L','S') and
             h.get('ctrl','0')=='0' and 'velset' in h,'unsupported borrowed header')
        vel=[checked(expr(v)) for v in split_values(h['velset'])]
        need(len(vel)==2,'unsupported state velocity')
        controllers=[]
        for c in s['controllers']:
            kind=c['type'];p,all_,groups=fields(c)
            need(c['semantics']=={'persistent':'1','ignorehitpause':'0'} and kind in OPS and
                 set(p)<=OPS[kind] and len([v for k,v in c['entries'] if k=='type'])==1,'unsupported borrowed controller')
            for e in all_+[e for g in groups for e in g]:
                checked(e,allow_peer=True)
                uses_peer|=peer_expression(e)
            if kind=='nothitby':
                need(p.get('value')=='SCA' and p.get('time','1')=='1','unsupported protection')
                effect={}
            elif kind=='screenbound':
                need(set(p)==OPS[kind] and p['value']=='1','unproved screen-bound stage policy')
                camera=split_values(p['movecamera'])
                need(len(camera)==2 and all(v in ('0','1') for v in camera),'unsupported camera axes')
                effect=dict(value=checked(expr(p['value'])),movecamera=[checked(expr(v)) for v in camera])
                uses_screen=True
            else:
                need(bool(p) and (kind in ('velset','veladd','velmul','posset') or
                     ('spacing' in p if kind=='makedust' else 'value' in p)),'missing controller parameter')
                effect={k:checked(expr(v)) for k,v in p.items()}
            if kind in ('changeanim2','changeanim','changestate','selfstate'):
                values=finite_values(p['value']);need(values is not None,'unbounded destination')
                for dest in values:
                    if kind=='changestate':pending.append(dest)
                    elif kind=='selfstate':
                        need(receiver.state_ref(dest,'receiver')['status'] in ('localDeclared','externalCommonDeclared'),'missing receiver return')
                        returns.add(dest)
                    elif kind=='changeanim2':track(issuer,'issuer',dest)
                    else:track(receiver,'receiver',dest)
            controllers.append(dict(kind=kind,all=all_,groups=groups,effect=effect,line=c['line']))
        states[n]=dict(state=n,velocity=vel,controllers=controllers)
    need(returns,'borrowed chain lacks owner return')
    result=dict(schema='borrowed-body-v1',issuer=issuer.archive,receiver=receiver.archive,
                issuerIdentity=issuer.identity(),receiverIdentity=receiver.identity(),entry=entry,
                states=[states[n] for n in sorted(states)],tracks=[tracks[k] for k in sorted(tracks)],returns=sorted(returns))

    if uses_peer or uses_screen:
        result.update(schema='borrowed-body-v2',context=dict(enemyState=uses_peer,screenBound=uses_screen))
    return result
