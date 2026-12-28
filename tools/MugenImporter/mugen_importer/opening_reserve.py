"""Original Reserve 9900 first quiet body, with explicit logical observations."""
from .opening_product import PINS,require,digest,wire,rows,document,node
from .opening_negative import load
from .source_ir import select_archive_positive_states
from .expressions import Expr,evaluate
import re,math
from .opening_tail import f32

def compile_reserve(ir,actor,engine,archive):
    a=load(actor,digest(actor))
    require(a['archive']==archive,'foreign Reserve archive')
    for name,h in PINS.items():
        require(digest((engine/name).read_bytes())==h,'native source changed')
    neg,=[x for x in ir['states'] if x['number']==-2]
    require(rows(neg)[18]==a['reserve'],'foreign Reserve creator')
    chosen,_=select_archive_positive_states(ir)
    r,=[x for x in chosen['states'] if x['number']==9900]
    return wire(dict(format=1,archive=archive,actor=digest(actor),creator=a['reserve'],
        body=dict(state=9900,ownerSha256=ir['sourceFiles'][r['file']],line=r['line'],header=r['entries'],rows=rows(r)),
        dependencyClosed=False,finalLinked=False))

def reserve_first(product,pin,facts):
    d=load(product,pin)
    require(set(facts)=={'side','phase','seed','rootLife','peerLife','parentFvars'},'foreign Reserve observation')
    require(type(facts['side'])==type(facts['phase'])==int and facts['side'] in (1,2) and facts['phase'] in (0,1),'unproved intro')
    require(type(facts['seed'])==int and 0<facts['seed']<2147483647 and all(type(facts[k])==int and facts[k]>0 for k in ('rootLife','peerLife')),'unproved life/seed')
    parent=facts['parentFvars']
    require(type(parent)==list and len(parent)==40 and all(type(x) in (int,float) and math.isfinite(x) and (x==0 or i in (0,1,2,3,7,8,12,16)) and f32(x)==x for i,x in enumerate(parent)),'unproved initial Reserve parent bank')
    parent=list(parent);v=[0]*60;requests=[];visits=[]
    def lit(x):return Expr('number',str(x))
    def ev(raw):
        def rewrite(e):
            if e.kind=='redirect':
                who,q=e.args
                if who==Expr('symbol','parent'):
                    if q.kind=='call' and q.value=='fvar':
                        require(len(q.args)==1 and q.args[0].kind=='number','foreign parent slot')
                        i=int(q.args[0].value);require(0<=i<40,'parent slot')
                        return lit(parent[i])
                    o={'teamside':facts['side'],'life':facts['rootLife'],'alive':1,'win':0}
                    require(q.kind=='symbol' and q.value in o,'unproved parent observation')
                    return lit(o[q.value])
                require(who==Expr('symbol','enemy') and q==Expr('symbol','life'),'unproved Reserve enemy')
                return lit(facts['peerLife'])
            return Expr(e.kind,e.value,tuple(rewrite(x) for x in e.args))
        return evaluate(rewrite(node(raw)),{'time':0,'numenemy':1,'roundstate':facts['phase'],**{f'var({i})':x for i,x in enumerate(v)}})
    def val(s):return ev(document(s))
    def pair(s):
        depth=0;cuts=[]
        for i,c in enumerate(s):
            if c=='(':depth+=1
            if c==')':depth-=1
            if c==',' and depth==0:
                # Source redirect comma only occurs inside the reached ifelse.
                cuts.append(i)
        require(depth==0 and len(cuts)==1,'unproved position tuple')
        i=cuts[0];return [int(val(s[:i])),int(val(s[i+1:]))]
    for row in d['body']['rows']:
        fired=all(ev(x) for x in row['all']) and any(all(ev(x) for x in g) for g in row['groups'])
        visits.append([row['site'],bool(fired)])
        if not fired:continue
        k=row['kind'];p=dict(row['params']);require(len(p)==len(row['params']),'duplicate Reserve params')
        e=dict(site=row['site'],kind=k)
        if k in ('varset','parentvarset'):
            w={x:y for x,y in p.items()if x!='persistent'}
            require(len(w)==1,'unproved Reserve bank write')
            slot,value=next(iter(w.items()));m=re.fullmatch(r'(var|fvar)\((\d+)\)',slot);require(m,'unlinked Reserve slot')
            i=int(m[2]);b=parent if k=='parentvarset' else v
            require((m[1]=='fvar')==(k=='parentvarset') and 0<=i<len(b),'wrong Reserve bank')
            b[i]=float(val(value)) if k=='parentvarset' else int(val(value))
            e.update(slot=i,value=b[i])
        elif k=='posadd':require(set(p)=={'x'},'unproved Reserve x');e['x']=int(val(p['x']))
        elif k=='posset':require(set(p)=={'y'},'unproved Reserve y');e['y']=int(val(p['y']))
        elif k=='turn':require(not p,'unproved Reserve turn')
        elif k=='removeexplod':require(p=={'id':'30000'},'unproved Reserve removal');e['id']=30000
        elif k=='explod':
            require(p['id']=='30000','foreign Reserve effect')
            e.update(id=30000,anim=int(val(p['anim'])),pos=pair(p['pos']),params=p)
        else:raise ValueError('unlinked reached Reserve controller '+k)
        requests.append(e)
    return dict(vars=v,parentFvars=parent,seed=facts['seed'],draws=[],visits=visits,requests=requests,allocated=False)
