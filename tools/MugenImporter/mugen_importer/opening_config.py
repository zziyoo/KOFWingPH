"""Evaluate all actual Config helper controllers in explicitly quiet intro.

No native actor creation/graphics claim; root/helper observations are supplied.
"""
from .opening_product import require,node,document
from .opening_negative import load,_bank,_set
from .expressions import Expr,evaluate

def config_tick(prefix,pin,facts,*,allow_human_detector=False):
    d=load(prefix,pin)
    require(set(facts)=={'side','root','local','explods','rootState','peerState','time','peerTime'},'unproved Config observation')
    require(type(facts['side'])==int and facts['side']in (1,2) and type(facts['time'])==type(facts['peerTime'])==int and
            0<=facts['time']==facts['peerTime']<=1000 and facts['rootState']in (5900,190,191,192,193) and facts['peerState']in (5900,190,191,192,193),'unproved quiet Config clock')
    root=_bank(facts['root']);local=_bank(facts['local'])
    require(type(allow_human_detector)==bool and root[59] in ((0,-1) if allow_human_detector else (0,)) and root[9]in (0,1) and root[37]in (0,1),'unproved human Config root')
    counts=facts['explods']
    require(type(counts)==list and len(counts)==len(set(counts)) and set(counts)<={7600},'unproved quiet Config Explod count')
    body,=[b for b in d['helpers']if b['state']==40000]
    visits=[];requests=[]
    def literal(x):return Expr('string',x) if type(x)==str else Expr('number',str(x))
    def ev(expr):
        def rewrite(e):
            if e.kind=='redirect':
                who,q=e.args
                if who==Expr('symbol','root'):
                    if q.kind=='call' and q.value=='var':
                        require(len(q.args)==1 and q.args[0].kind=='number','unlinked Config root var')
                        return literal(root[int(q.args[0].value)])
                    facts2={'alive':1,'life':d['lifeMax'],'lifemax':d['lifeMax'],'stateno':facts['rootState'],
                            'statetype':'S','movetype':'I','hitover':0}
                    require(q.kind=='symbol' and q.value in facts2,'unlinked Config root observation')
                    return literal(facts2[q.value])
                require(who==Expr('symbol','enemy') and q==Expr('symbol','time'),'unlinked Config peer observation')
                return literal(facts['peerTime'])
            if e.kind=='call' and e.value=='numhelper':
                require(e.args==(Expr('number','6510'),),'unlinked Config helper')
                return literal(0)
            if e.kind=='call' and e.value=='numexplod':
                require(len(e.args)==1,'unlinked Config effect query')
                i=int(evaluate(rewrite(e.args[0]),{}))
                require(i in (7600,7601,7610,7611,7620,7621),'foreign Config effect')
                return literal(int(i in counts))
            return Expr(e.kind,e.value,tuple(rewrite(x)for x in e.args))
        return evaluate(rewrite(node(expr)),{'teamside':facts['side'],'p2movetype':'I','p2stateno':facts['peerState'],
                            **{f'var({i})':x for i,x in enumerate(local)},'fvar(2)':0})
    for row in body['rows']:
        fired=all(ev(x)for x in row['all']) and any(all(ev(x)for x in g)for g in row['groups'])
        visits.append([row['site'],bool(fired)])
        if not fired:continue
        k=row['kind'];p=dict(row['params']);require(len(p)==len(row['params']),'duplicate effect parameter')
        effect=dict(site=row['site'],kind=k)
        if k in ('varset','parentvarset'):
            i,v=_set(p,ev,root if k=='parentvarset' else local);effect.update(slot=i,value=v)
        elif k in ('assertspecial','nothitby'):effect['params']=p
        elif k in ('explod','removeexplod'):
            effect['id']=int(ev(document(p['id'])))
            require(effect['id']in (7600,7601,7610,7611,7620,7621),'unproved Config effect ID')
            if k=='explod':
                effect['animation']=int(ev(document(p['anim'])))
                require(effect['id']==7600 and effect['animation']==(7600 if facts['side']==1 else 7650),'unproved quiet display')
            effect['params']=p
        else:raise ValueError('unlinked reached Config controller')
        requests.append(effect)
    return dict(root=root,local=local,visits=visits,requests=requests,allocated=False)
