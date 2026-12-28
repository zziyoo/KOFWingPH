"""Source-ordered beginning-round menu helper requests, independently scoped.

Inputs are explicit native-style observations; this is not a command decoder,
allocation manager, round scheduler, audio renderer or role activation.
"""
from .opening_product import PINS,require,digest,wire,rows,node,document
from .opening_negative import load,_bank
from .expressions import Expr,evaluate
from .source_ir import select_archive_positive_states
import json,re

def compile_menu(ir,prefix,opening,engine):
    for name,h in PINS.items():require(digest((engine/name).read_bytes())==h,'native source changed')
    p=load(prefix,digest(prefix));o=json.loads(opening)
    require(p['opening']==digest(opening) and p['archive']==o['archive'],'source identity')
    chosen,_=select_archive_positive_states(ir)
    r,=[x for x in chosen['states']if x['number']==7600]
    h,=[x for x in p['helpers']if x['state']==7600]
    require(h['rows']==rows(r) and h['ownerSha256']==ir['sourceFiles'][r['file']],'changed helper body')
    creator=p['negative'][1]['rows'][15]
    cp=dict(creator['params'])
    require(creator['kind']=='helper' and cp['id']==cp['stateno']=='7600' and cp['keyctrl']=='1' and cp['persistent']=='0','unproved command owner')
    names={'Grant','Kain','start','fwd','back'};commands=[]
    for c in ir['commands']:
        d=dict(c['entries']);name=d.get('name','').strip('"')
        if name not in names:continue
        require(set(d)=={'name','command','time'},'unlinked command definition')
        commands.append(dict(name=name,command=d['command'],time=int(d['time']),line=c['line'],ownerSha256=ir['sourceFiles'][c['file']]))
    require(len(commands)==len(names) and {x['name']for x in commands}==names,'ambiguous menu command')
    # Reference the actual opening transfer predicates rather than claiming a
    # DestroySelf request has already retired the object in native root order.
    transfers=[]
    for state in (191,192,193):
        b,=[x for x in o['positive']if x['state']==state]
        q,=[x for x in b['rows']if x['kind']=='changestate' and dict(x['params'])['value']=='0']
        require('7600' in json.dumps(q),'missing actual menu dependency')
        transfers.append(dict(state=state,site=q['site'],row=q))
    return wire(dict(format=1,prefix=digest(prefix),archive=p['archive'],creator=creator,body=h,commands=commands,terminalTransfers=transfers,dependencyClosed=False,finalLinked=False))

def menu_tick(product,pin,facts):
    d=load(product,pin)
    require(set(facts)=={'side','pal','time','roundstate','rootX','p2dist','commands','explods','config','root','local'},'unproved menu facts')
    require(all(type(facts[k])==int for k in ('side','pal','time','roundstate','rootX','p2dist')) and
            facts['side']in (1,2) and 1<=facts['pal']<=12 and 0<=facts['time']<=1000 and 0<=facts['roundstate']<=2,'menu scalar scope')
    config=_bank(facts['config']);root=_bank(facts['root']);local=_bank(facts['local'])
    require(config[1]==5 and config[4]==0 and config[10]==1 and root[9]in (0,1) and root[10]in (0,1,2) and local[1]==0 and local[2]>=0 and local[3]in (0,1),'Config and live menu observations')
    cmds=facts['commands'];known={x['name']for x in d['commands']}
    require(type(cmds)==list and len(cmds)==len(set(cmds)) and set(cmds)<=known,'unlinked named command observation')
    counts=facts['explods'];require(type(counts)==list and len(counts)==len(set(counts)) and set(counts)<={7560,7561},'unlinked live Explod observation')
    counts=set(counts)
    base={'ishelper':1,'time':facts['time'],'roundstate':facts['roundstate'],'teamside':facts['side'],'p2dist x':facts['p2dist']}
    visits=[];requests=[];destroy=False
    def number(v):return Expr('number',str(v))
    def slot(e):
        require(e.kind=='call' and e.value=='var' and len(e.args)==1 and e.args[0].kind=='number','unlinked variable query')
        i=int(e.args[0].value);require(0<=i<60,'variable slot');return i
    def ev(e):
        n=node(e)
        if n.kind=='assign':
            require(n.value==':=' and slot(n.args[0])==3 and n.args[1].kind=='number' and int(n.args[1].value)in (1,2,3),'unlinked trigger assignment')
            local[3]=int(n.args[1].value)
            return local[3]
        def rewrite(x):
            if x.kind=='redirect':
                who,what=x.args
                if who==Expr('symbol','root'):
                    if what==Expr('symbol','palno'):return number(facts['pal'])
                    if what==Expr('symbol','pos x'):return number(facts['rootX'])
                    return number(root[slot(what)])
                require(who==Expr('call','helper',(number(40000),)),'unlinked helper redirect')
                return number(config[slot(what)])
            if x.kind=='binary' and x.value=='=' and x.args[0]==Expr('symbol','command'):
                require(x.args[1].kind=='string' and x.args[1].value in known,'unlinked command')
                return number(int(x.args[1].value in cmds))
            if x.kind=='call' and x.value=='numexplod':
                require(len(x.args)==1 and x.args[0].kind=='number' and int(x.args[0].value)in (7560,7561),'unlinked Explod count')
                return number(int(int(x.args[0].value)in counts))
            return Expr(x.kind,x.value,tuple(rewrite(y)for y in x.args))
        return evaluate(rewrite(n),{**base,**{f'var({i})':v for i,v in enumerate(local)}})
    for row in d['body']['rows']:
        fired=all(ev(x)for x in row['all']) and any(all(ev(x)for x in g)for g in row['groups'])
        visits.append([row['site'],bool(fired)])
        if not fired:continue
        kind=row['kind'];p=dict(row['params']);require(len(p)==len(row['params']),'duplicate menu parameter')
        effect=dict(site=row['site'],kind=kind)
        if kind in ('varset','varadd','parentvarset','parentvaradd'):
            require(len(p)==1,'unlinked menu variable write')
            k,value=next(iter(p.items()));m=re.fullmatch(r'var\((\d+)\)',k)
            require(m and int(m[1])<60,'variable write slot')
            i=int(m[1]);bank=root if kind.startswith('parent') else local
            val=int(ev(document(value)))
            bank[i]=bank[i]+val if kind.endswith('add') else val
            effect.update(slot=i,value=bank[i])
        elif kind=='posset':
            effect.update(x=ev(document(p['x'])),y=ev(document(p['y'])))
        elif kind in ('explod','removeexplod'):
            i=int(p['id']);require(i in (7560,7561,7562),'unlinked menu object')
            effect.update(id=i,params=p)
            # Requests only. No current subsequent NumExplod of the same
            # created or removed ID is used by this exact source body.
        elif kind in ('assertspecial','nothitby','turn','ctrlset','playsnd'):
            effect['params']=p
        elif kind=='destroyself':
            require(row['site']==28,'unexpected retirement site');destroy=True
        else:raise ValueError('unlinked reached menu controller '+kind)
        requests.append(effect)
    return dict(root=root,local=local,visits=visits,requests=requests,destroyRequested=destroy,allocated=False)
