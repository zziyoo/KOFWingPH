"""Source-ordered post-prefix root negative execution for quiet first-round facts.

The root observations and successful object readbacks are explicit. Not a native
scheduler, command decoder, positive state host, or fighting role.
"""
from .opening_product import PINS,require,digest,wire,rows,node,document,rand
from .opening_negative import load,_bank
from .expressions import Expr,evaluate
import json,struct,re,math
from functools import lru_cache

@lru_cache(maxsize=2)
def _loaded(product,pin):return load(product,pin)

def f32(x):
    v=struct.unpack('<f',struct.pack('<f',float(x)))[0]
    require(math.isfinite(v),'nonfinite source float')
    return v

def compile_tail(ir,opening,prefix,engine):
    for name,h in PINS.items():require(digest((engine/name).read_bytes())==h,'native source changed')
    p=load(prefix,digest(prefix));o=json.loads(opening)
    require(p['opening']==digest(opening) and p['archive']==o['archive'],'foreign root source')
    compiled=[]
    for n in (-2,-1):
        r,=[x for x in ir['states']if x['number']==n];original,=[x for x in o['negative']if x['state']==n]
        q=rows(r)
        require(q==original['rows'] and original['ownerSha256']==ir['sourceFiles'][r['file']],'changed negative source')
        compiled.append(dict(state=n,rows=q[18:]if n==-2 else q))
    data,=[dict(x['entries']) for x in ir['otherSections']if x['file']==ir['sourceInfo']['characterCnsMember'] and x['title']=='data']
    return wire(dict(format=1,archive=p['archive'],prefix=digest(prefix),opening=digest(opening),negative=compiled,
                     lifeMax=int(data['life']),attack=int(data['attack']),dependencyClosed=False,finalLinked=False))

def tail_tick(product,pin,facts,*,allow_human_detector=False,allow_reserve_flags=False,allow_opening_choice=False):
    d=_loaded(product,pin)
    require(set(facts)=={'seed','state','phase','time','gameTime','peerState','peerTime','peerName','peerAuthor','peerYaccel',
                        'power','vars','fvars','config','menuLive','reserveLive','modeLive','aiHelperLive','aiHelperAfter','aiHelperVar59',
                        'markerCount','peerMarkerCount','peerHide','bodyDistance'},'unproved tail observation')
    require(type(facts['seed'])==int and 0<facts['seed']<2147483647 and facts['state']in (5900,190,191,192,193) and facts['peerState']in (5900,190,191,192,193)
            and facts['phase']in (0,1) and facts['peerName']=='Clone Zero' and facts['peerAuthor']=='ikaruga','unproved quiet intro observation')
    require(all(type(facts[k])==int and facts[k]>=0 for k in ('time','gameTime','peerTime','power','bodyDistance')) and facts['power']<=3000 and
            all(type(facts[k])==bool for k in ('menuLive','reserveLive','modeLive','aiHelperLive','aiHelperAfter')) and
            all(facts[k] in (0,1) for k in ('markerCount','peerMarkerCount','peerHide')) and type(allow_human_detector)==bool
            and facts['aiHelperVar59'] in ((0,-1) if allow_human_detector and facts['aiHelperLive'] else (0,)),'unproved object/clock observation')
    require(not facts['aiHelperLive'] or facts['aiHelperAfter'],'unproved pre-existing helper loss')
    v=_bank(facts['vars']);c=_bank(facts['config']);fv=facts['fvars']
    require(not (allow_human_detector and v[59]==-1 and not facts['aiHelperLive'] and facts['aiHelperAfter']),'detected root cannot create detector')
    require(type(fv)==list and len(fv)==40 and all(type(x)in (int,float) and math.isfinite(x) for x in fv),'float bank')
    fv=[f32(x)for x in fv]
    require(type(allow_reserve_flags)==bool and (not allow_reserve_flags or facts['reserveLive'] and fv[38:40]==[1.,1.]),'unproved Reserve flags')
    allowed_float_slots=(0,1,2,3,7,8,12,16,38,39) if allow_reserve_flags else (0,1,2,3,7,8,12,16)
    require(type(allow_opening_choice)==bool and (not allow_opening_choice or v[0] in (0,1,2) and (facts['state'] not in (191,192,193) or v[0]==facts['state']-191)),'unproved intro choice')
    allowed_int_slots=(0,9,10,21,24,36,37,55,56,57,59) if allow_opening_choice else (9,10,21,24,36,37,55,56,57,59)
    require(v[59] in ((0,-1) if allow_human_detector else (0,)) and v[58]==0 and v[9]in (0,1) and v[40]==0 and
            all(x==0 for i,x in enumerate(v)if i not in allowed_int_slots) and
            fv[18]==0 and all(x==0 or i in allowed_float_slots for i,x in enumerate(fv)),'unproved human quiet bank')
    require(c in ([0]*60,[5 if i==1 else 1 if i in (2,3,10) else 0 for i in range(60)]),'unproved Config observation')
    seed=facts['seed'];draws=[];visits=[];requests=[];power=facts['power'];powerRequest=None;site=None;state=None
    # Scope explicitly says living standing idle root and peer, no contacts,
    # target/guard threat/hitpause, no team partners, no AI, no special peers.
    obs={'alive':1,'ishelper':0,'numenemy':1,'numtarget':0,'numpartner':0,'numproj':0,'roundstate':facts['phase'],'roundno':1,'roundsexisted':0,
         'stateno':facts['state'],'p2stateno':facts['peerState'],'statetype':'S','p2statetype':'S','movetype':'I','p2movetype':'I','ctrl':0,
         'time':facts['time'],'gametime':facts['gameTime'],'anim':facts['state'] if facts['state']>=191 and facts['state']<=193 else 0,
         'movecontact':0,'movereversed':0,'movehit':0,'moveguarded':0,'projcontact':0,'projhit':0,'hitpausetime':0,'inguarddist':0,'matchover':0,'winko':0,
         'life':d['lifeMax'],'lifemax':d['lifeMax'],'p2name':facts['peerName'].lower(),'p4name':'','teammode':'single','turns':'turns','single':'single','simul':'simul',
         'pos y':0,'vel x':0,'vel y':0,'p2bodydist x':facts['bodyDistance'],'p2bodydist y':0,'id':1,
         'data.attack':'data.attack','movement.yaccel':'movement.yaccel'}
    helper_counts={7600:int(facts['menuLive']),9900:int(facts['reserveLive']),7500:int(facts['modeLive'] and v[9]==0),7510:int(facts['modeLive'] and v[9]==1),
                   7530:0,7540:0,6500:0,8100:0,30000:int(facts['aiHelperLive'])}
    def literal(x):
        if isinstance(x,str):return Expr('string',x.lower())
        if type(x)==int:return Expr('number',str(x))
        # decimal spelling avoids scientific notation in the existing AST.
        return Expr('number',format(float(x),'.32f'))
    def draw(lo,hi):
        nonlocal seed
        seed,val=rand(seed,lo,hi);draws.append(dict(state=state,site=site,lo=lo,hi=hi,seed=seed,value=val));return val
    def expr(n):
        def rewrite(e):
            if e.kind=='string':return literal(e.value)
            if e.kind=='symbol' and e.value=='random':return literal(draw(0,999))
            if e.kind=='assign':
                require(e.value==':=' and len(e.args)==2 and e.args[0].kind=='call' and e.args[0].value in ('var','fvar'),'unproved assignment')
                t=e.args[0];require(len(t.args)==1 and t.args[0].kind=='number','unproved assignment slot')
                i=int(t.args[0].value);b=v if t.value=='var'else fv;require(0<=i<len(b),'assignment bounds')
                val=expr(e.args[1]);b[i]=int(val) if b is v else f32(val);return literal(b[i])
            if e.kind=='redirect':
                who,q=e.args
                if who.kind=='call' and who.value=='helper':
                    require(len(who.args)==1 and who.args[0].kind=='number','unlinked helper selector')
                    hid=int(who.args[0].value);require(q.kind=='call' and q.value=='var' and len(q.args)==1 and q.args[0].kind=='number','unlinked helper bank')
                    i=int(q.args[0].value)
                    if hid==40000:return literal(c[i])
                    if hid==30000:
                        require(helper_counts[30000]==1 and i==59,'unlinked AI helper readback')
                        return literal(facts['aiHelperVar59'])
                    raise ValueError('unlinked helper bank '+str(hid))
                require(who.kind in ('symbol','call') and who.value in ('enemy','enemynear'),'unproved peer selector')
                if who.kind=='call':require(len(who.args)==1 and expr(who.args[0])==0,'unproved enemy index')
                if q.kind=='symbol':
                    peer={'name':facts['peerName'],'authorname':facts['peerAuthor'],'stateno':facts['peerState'],'time':facts['peerTime'],'statetime':facts['peerTime'],
                          'ctrl':0,'statetype':'S','movetype':'I','life':d['lifeMax'],'vel y':0,'teammode':'single','hitshakeover':0}
                    require(q.value in peer,'unlinked peer symbol '+q.value)
                    return literal(peer[q.value])
                require(q.kind=='call' and len(q.args)==1,'unproved peer function')
                x=q.args[0]
                if q.value=='const' and x==Expr('symbol','movement.yaccel'):return literal(facts['peerYaccel'])
                if q.value=='gethitvar' and x.value in ('yaccel','hittime','slidetime','damage','hitshaketime'):return literal(0)
                if q.value=='numexplod' and x.kind=='number' and int(x.value) in (78412,78413,78419,78461,78441):return literal(facts['peerMarkerCount'] if x.value=='78412' else 0)
                if q.value=='var' and x.kind=='number' and int(x.value) in (37,43):return literal(facts['peerHide'] if x.value=='37' else 0)
                if q.value=='fvar' and x.kind=='number' and int(x.value) in (21,35):return literal(0.0)
                raise ValueError('unlinked peer function '+q.value)
            if e.kind=='call':
                if e.value=='numhelper':
                    i=int(expr(e.args[0]));require(i in helper_counts,'unlinked helper count '+str(i));return literal(helper_counts[i])
                if e.value=='numtarget':
                    require(len(e.args)==1 and expr(e.args[0]) in (0,10,20,30),'unlinked target observation');return literal(0)
                if e.value=='ishelper':
                    require(len(e.args)==1,'unlinked ishelper');return literal(0)
                if e.value=='numexplod':
                    require(len(e.args)==1 and expr(e.args[0])==78000,'unlinked root effect');return literal(0)
                if e.value=='gethitvar':
                    require(len(e.args)==1 and e.args[0].value in ('animtype','damage'),'unlinked hit observation');return literal(0)
                if e.value=='cond':
                    require(len(e.args)==3,'unlinked conditional');return literal(expr(e.args[1]if expr(e.args[0])else e.args[2]))
            return Expr(e.kind,e.value,tuple(rewrite(x)for x in e.args))
        ctx={**obs,'power':power,'const(data.attack)':d['attack'],**{f'var({i})':x for i,x in enumerate(v)},**{f'fvar({i})':x for i,x in enumerate(fv)}}
        # Recursive rewrite may execute trigger assignments, so refresh banks.
        r=rewrite(n);ctx.update({f'var({i})':x for i,x in enumerate(v)});ctx.update({f'fvar({i})':x for i,x in enumerate(fv)})
        return evaluate(r,ctx)
    def ev(x):return expr(node(x))
    def val(s):return ev(document(s))
    def write(p,kind):
        q={k:x for k,x in p.items() if k not in ('ignorehitpause','supermovetime','pausemovetime')}
        if set(q) in ({'v','value'},{'fv','value'}):
            b=v if 'v'in q else fv;i=int(q.get('v',q.get('fv')));value=val(q['value'])
        else:
            require(len(q)==1,'unlinked variable parameters')
            k,x=next(iter(q.items()));m=re.fullmatch(r'(f?var)\((\d+)\)',k);require(m,'unlinked root bank')
            b=v if m[1]=='var'else fv;i=int(m[2]);value=val(x)
        require(0<=i<len(b),'bank bounds')
        if kind=='varadd':value+=b[i]
        b[i]=int(value) if b is v else f32(value)
        return dict(bank='int' if b is v else 'float',slot=i,value=b[i])
    for body in d['negative']:
        state=body['state']
        for row in body['rows']:
            site=row['site']
            try:
                fired=all(ev(x)for x in row['all']) and any(all(ev(x)for x in g)for g in row['groups'])
                visits.append([state,site,bool(fired)])
                if not fired:continue
                k=row['kind'];p=dict(row['params']);require(len(p)==len(row['params']),'duplicate reached parameter')
                e=dict(state=state,site=site,kind=k)
                if k in ('varset','varadd'):e.update(write(p,k))
                elif k=='varrandom':
                    require(set(p)=={'v','range'},'unlinked random parameters');i=int(p['v']);lo,hi=map(int,p['range'].split(','))
                    v[i]=draw(lo,hi);e.update(slot=i,value=v[i])
                elif k=='null':continue
                elif k=='helper':
                    i=int(p['id']);require(i in (9900,7500,7510,30000),'unlinked quiet helper request')
                    e.update(id=i,params=p)
                    if i==30000:
                        helper_counts[i]=int(facts['aiHelperAfter']);e['observedCountAfterRequest']=helper_counts[i]
                elif k=='powerset':powerRequest=int(val(p['value']));power=powerRequest;e.update(value=power)
                elif k in ('attackmulset','defencemulset'):e.update(value=f32(val(p['value'])))
                elif k in ('displaytoclipboard','appendtoclipboard'):
                    # The exact reached source debug parameters have no nested
                    # comma and must be read in order, not just inventoried.
                    args=p['params'].split(',')
                    require(len(args)==5 and all(x.count('(')==x.count(')')for x in args),'unlinked debug values')
                    e.update(values=[float(val(x)) for x in args],params=p)
                elif k in ('assertspecial','stopsnd','removeexplod'):e.update(params=p)
                else:raise ValueError('unlinked reached controller '+k)
                requests.append(e)
            except (ValueError,KeyError,TypeError) as ex:
                raise ValueError(f'quiet negative boundary {state}/{site}: {ex}')from ex
    return dict(vars=v,fvars=fv,powerRequest=powerRequest,seed=seed,draws=draws,visits=visits,requests=requests,allocated=False)
