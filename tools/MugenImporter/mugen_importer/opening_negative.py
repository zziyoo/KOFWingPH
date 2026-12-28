"""Bounded ordered root and Config prefixes, not a native object scheduler.

Unknown reachable effects or observations fail. Requests do not allocate real
objects, mutate native life, consume actual persistence, or authorize rendering.
"""
from .opening_product import PINS,require,digest,wire,rows,node,document
from .expressions import Expr,evaluate
from .source_ir import select_archive_positive_states
from .sff import read_sff
import json,re

def compile_prefix(ir,opening,engine,sprite_source):
    for name,h in PINS.items():
        require(digest((engine/name).read_bytes())==h,'native source changed')
    d=json.loads(opening)
    require(not d['dependencyClosed'] and not d['finalLinked'],'unproved opening source')
    require(d['native']==PINS,'opening native mismatch')
    neg=[]
    for n in (-3,-2):
        r,=[x for x in ir['states']if x['number']==n]
        compiled=rows(r)
        original,=[x for x in d['negative']if x['state']==n]
        require(original['rows']==compiled and original['ownerSha256']==ir['sourceFiles'][r['file']],'opening provenance mismatch')
        neg.append(dict(state=n,rows=compiled[:15 if n==-3 else 18]))
    selected,_=select_archive_positive_states(ir)
    helpers=[]
    for n in (40000,7600,99999,9900):
        r,=[x for x in selected['states']if x['number']==n]
        helpers.append(dict(state=n,owner=r['file'],ownerSha256=ir['sourceFiles'][r['file']],line=r['line'],header=r['entries'],rows=rows(r)))
    a,=[x for x in ir['actions']if x['action']==9999]
    require(len(a['frames'])==1,'marker animation scope')
    f=a['frames'][0]
    require(sprite_source is not None and sprite_source[1],'missing original sprite source')
    keys={(s.group,s.image)for s in read_sff(sprite_source[1])}
    marker=dict(animation=9999,referenced=[f['group'],f['image']],spritePresent=(f['group'],f['image'])in keys,sff=digest(sprite_source[1]))
    return wire(dict(format=1,opening=digest(opening),archive=d['archive'],negative=neg,helpers=helpers,
                     marker=marker,openingAir=d['actions']['0'],lifeMax=d['lifeMax'],dependencyClosed=False,finalLinked=False))

def load(product,pin):
    require(digest(product)==pin,'product changed')
    d=json.loads(product)
    require(d['format']==1 and not d['dependencyClosed'] and not d['finalLinked'],'unproved product')
    return d

def _bank(v):
    require(type(v)==list and len(v)==60 and all(type(x)==int and -(2**31)<=x<2**31 for x in v),'bank')
    return list(v)

def _set(p,ev,v):
    fields=[(k,val)for k,val in p.items()if k!='ignorehitpause']
    require(len(fields)==1,'unlinked variable controller')
    k,val=fields[0];m=re.fullmatch(r'var\((\d+)\)',k)
    require(m and int(m[1])<60,'unlinked variable slot')
    i=int(m[1]);v[i]=int(ev(document(val)))
    return i,v[i]

def execute_prefix(product,pin,facts):
    d=load(product,pin)
    require(set(facts)=={'pal','side','existing','life','vars'} and type(facts['pal'])==int and 1<=facts['pal']<=12 and facts['side'] in (1,2) and type(facts['existing'])==bool and facts['life']==d['lifeMax'],'unproved first-round observation')
    v=_bank(facts['vars']);require(v[59]==0 and v[39] in (0,1),'human first-round bank')
    # Explicit narrow observation: living grounded first-round root, no targets,
    # no guard threat, no opponent marker. Existing is a separate hypothetical
    # observation of all four already allocated objects, not an allocation result.
    counts={n:int(facts['existing']) for n in (78412,40000,7600,99999)}
    base=dict(alive=1,ishelper=0,numtarget=0,numenemy=1,inguarddist=0,roundstate=0,roundno=1,roundsexisted=0,
              stateno=5900,statetype='S',animtime=-sum(d['openingAir']),movecontact=0,movereversed=0,
              p2name='Clone Zero',p4name='',teammode='single',turns='turns',single='single',palno=facts['pal'],
              lifemax=d['lifeMax'],life=facts['life'])
    def ev(expr):
        def rewrite(e):
            if e.kind=='redirect':
                require(e.args[0]==Expr('symbol','enemy'),'unlinked redirect')
                x=e.args[1]
                if x==Expr('symbol','authorname'):return Expr('string','ikaruga')
                if x==Expr('symbol','backedgedist') or x==Expr('symbol','frontedgedist'):return Expr('number','100')
                if x==Expr('call','numexplod',(Expr('number','78441'),)):return Expr('number','0')
                raise ValueError('unlinked opponent observation')
            if e.kind=='call' and e.value in ('numtarget','numexplod','numhelper'):
                require(len(e.args)==1 and e.args[0].kind=='number','unlinked object query')
                i=int(e.args[0].value)
                require((e.value=='numtarget' and i==10) or (e.value=='numexplod' and i==78412) or (e.value=='numhelper' and i in (40000,7600,99999)),'unlinked object identity')
                return Expr('number',str(0 if e.value=='numtarget' else counts[i]))
            return Expr(e.kind,e.value,tuple(rewrite(x)for x in e.args))
        ctx={**base,**{f'var({i})':x for i,x in enumerate(v)},**{f'animelemtime({i})':-sum(d['openingAir'][:i-1]) if i<=len(d['openingAir']) else -sum(d['openingAir']) for i in (2,3,4,5,6,7,11,12)}}
        return evaluate(rewrite(node(expr)),ctx)
    visits=[];requests=[]
    for body in d['negative']:
        for row in body['rows']:
            fired=all(ev(x) for x in row['all']) and any(all(ev(x)for x in group) for group in row['groups'])
            visits.append([body['state'],row['site'],bool(fired)])
            if not fired:continue
            kind=row['kind'];p=dict(row['params']);require(len(p)==len(row['params']),'duplicate parameters')
            effect=dict(state=body['state'],site=row['site'],kind=kind)
            if kind=='varset':
                effect['slot'],effect['value']=_set(p,ev,v)
            elif kind=='null':
                continue # native Null ignores the apparent assignment parameter
            elif kind=='lifeset':
                effect['value']=int(ev(document(p['value'])))
                # No later life read exists within this prefix; host must settle.
            elif kind in ('helper','explod'):
                i=int(p['id']);require(i in counts and counts[i]==0,'foreign or duplicate object request')
                effect.update(id=i,params=p)
                # Request only. No synthetic object is added to observed counts.
                if kind=='explod':require(i==78412 and int(p['anim'])==d['marker']['animation'],'foreign marker')
                else:require(i==int(p['stateno']) and i in (40000,7600,99999),'foreign helper')
            else:raise ValueError('unlinked reached negative controller')
            requests.append(effect)
    return dict(vars=v,visits=visits,requests=requests,halt=[-2,18],allocated=False)

def config_prefix(product,pin,local,parent):
    d=load(product,pin);local=_bank(local);parent=_bank(parent)
    b,=[x for x in d['helpers']if x['state']==40000]
    writes=[]
    for r in b['rows'][:9]:
        def ev(e):return evaluate(node(e),{f'var({i})':x for i,x in enumerate(local)})
        require(all(ev(x)for x in r['all']) and any(all(ev(x)for x in g)for g in r['groups']), 'config guard not admitted')
        k=r['kind'];require(k in ('varset','parentvarset'),'unlinked config controller')
        i,value=_set(dict(r['params']),ev,local if k=='varset'else parent)
        writes.append([r['site'],k,i,value])
    return dict(local=local,parent=parent,writes=writes,halt=[40000,9])
