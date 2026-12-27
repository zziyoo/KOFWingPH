"""Source-owned isolated standing/walk executor material.
No gameplay publication or full native compilation claim: opaque triggers
remain blocked if their ordered native trigger group reaches them.
"""
from hashlib import sha256
import re,json
from .common_states import compile_library,require,PIN,FILE
from .common_walk import program as walk_program
from .source_ir import build_ir
from .expressions import parse_expression,ExpressionError
from .state200 import collision_boxes,read_sections

def compile_neutral(sources,air,provenance,*,normal200=False,contact200=False,settle200=False,recover200=False,session200=False,attack230=False,attack201=False,quiet_source=False,quiet_walk=False,quiet_attack=False,quiet_near205=False,ikemen_root=None):
    require(not quiet_walk or quiet_source,'walk requires quiet source proof')
    require(not quiet_attack or quiet_source and quiet_walk and normal200,'quiet attack scope')
    require(not quiet_source or not normal200 or quiet_attack,'quiet source entry only')
    require(not quiet_near205 or quiet_attack and recover200 and not(attack230 or attack201),'quiet near normal requires recovery proof')
    require(not (attack230 or attack201) or session200,'alternate attack requires session proof')
    require(not(attack230 and attack201),'ambiguous selected attack')
    attack_state=205 if quiet_near205 else 201 if attack201 else 230 if attack230 else 200
    attack_button='a' if attack230 else 'x'
    attack_hold=('hold' if quiet_attack else 'hold_')+attack_button
    require(not session200 or recover200,'session requires recovery proof')
    require(not recover200 or settle200,'recovery requires actual payment proof')
    require(not settle200 or contact200,'settlement requires contact proof')
    require(not contact200 or normal200,'contact requires normal source proof')
    ir=build_ir(sources,air);info=ir['sourceInfo']
    lib=compile_library(sources,air,ir,standing_only=True)
    require(lib is not None and 20 in lib['selected'] and (0 in lib['selected'])==quiet_source,'actual authored standing and public walk')
    require(not info.get('coordinateScopeError') and 'localcoord' not in info and 'ikemenversion' not in info and
            (quiet_source and 'mugenversion' not in info or re.fullmatch(r'\d{2},\d{2},\d{4}[a-z]?',info.get('mugenversion',''),re.I) is not None),
            'explicit legacy date and default 320x240 scope')
    require(not any(s['number']==-4 for s in ir['states']),'unproved earlier global state')
    require(sources.native_common.guard_bytecode is not None,'native trigger bytecode proof')
    rows=[]
    for n in ((-3,-2,-1,attack_state) if quiet_attack else (-3,-2,-1) if quiet_source else (-3,-2,-1,0,attack_state) if normal200 else (-3,-2,-1,0)):
        found=[s for s in ir['states'] if s['number']==n]
        require(len(found)==1,'unique source neutral/global body')
        row=found[0];head=dict(row['entries'])
        if n==0:
            require(len(head)==len(row['entries']) and set(head)<={'type','movetype','physics','sprpriority'} and
                    head.get('type')=='S' and head.get('movetype','I')=='I' and head.get('physics')=='S' and
                    head.get('sprpriority','0')=='0','unsupported authored stand header')
        if n==attack_state:
            require(len(head)==len(row['entries']) and set(head)<={'type','movetype','physics','ctrl','anim','poweradd','velset','juggle','sprpriority'} and
                head.get('type')=='S' and head.get('movetype')=='A' and head.get('physics')=='S' and head.get('ctrl')=='0' and
                head.get('anim')==str(attack_state) and re.fullmatch(r'0\s*,\s*0',head.get('velset','')) and head.get('poweradd','0')=='0',
                'unproved stationary normal attack header')
            require(re.fullmatch(r'\d{1,3}',head.get('juggle','')) is not None and re.fullmatch(r'-?\d{1,3}',head.get('sprpriority','0')) is not None,'unproved normal attack header operands')
            attack_header=dict(state=attack_state,animation=attack_state,ctrl=False,velocity=[0,0],powerAdd=0,juggle=int(head['juggle']),spritePriority=int(head.get('sprpriority','0')))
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
            if quiet_source and kind in ('varset','varadd'):
                keys=set(fields)-common
                try:
                    if keys=={'v','value'}:slot,val=number(fields['v']),fields['value']
                    elif len(keys)==1 and re.fullmatch(r'var\([0-9]{1,2}\)',next(iter(keys))):
                        k=next(iter(keys));slot,val=int(k[4:-1]),fields[k]
                    elif keys=={'fvar(1)'} and fields['fvar(1)']=='0':
                        slot,val=-1,'0'
                    else:raise ValueError('unproved quiet write')
                    require(-1<=slot<60,'quiet variable slot')
                    effect=dict(slot=slot,expression=parse_expression(val).document())
                except (ValueError,ExpressionError):effect=None
            elif quiet_source and kind=='displaytoclipboard':
                if set(fields)-common=={'text','params'} and fields['params'].replace(' ','').lower()=='p2bodydistx,p2bodydisty,enemynear,velx*20':
                    effect=dict(params=[parse_expression(e).document() for e in ('P2BodyDist X','P2BodyDist Y','enemynear,vel X*20')],
                        textSha256=sha256(fields['text'].encode()).hexdigest())
            elif quiet_source and kind=='explod' and fields.get('id')=='6000':
                literal={'postype':'left','bindtime':'-1','ownpal':'1','ontop':'1','supermovetime':'999','pausemovetime':'999'}
                if set(fields)-common==set(literal)|{'id','anim','pos'} and all(fields[k]==v for k,v in literal.items()) and fields['pos'].replace(' ','').lower()=='ifelse(teamside=1,10,gamewidth-43),gameheight-20':
                    effect=dict(id=6000,animation=parse_expression(fields['anim']).document(),x=parse_expression('ifelse(TeamSide=1,10,GameWidth-43)').document(),y=parse_expression('GameHeight-20').document())
            elif quiet_source and kind=='stopsnd' and set(fields)-common=={'channel'} and re.fullmatch(r'[0-9]{1,2}',fields['channel']):
                effect=dict(channel=int(fields['channel']))
            elif quiet_source and kind=='assertspecial' and set(fields)-common=={'flag'} and fields['flag']=='noshadow':
                effect=dict(flag='noshadow')
            elif quiet_attack and recover200 and kind=='varrandom' and set(fields)-common=={'v','range'} and fields['v']=='4' and fields['range'].replace(' ','')=='0,30':
                effect=dict(slot=4,min=0,max=30)
            elif quiet_attack and recover200 and n==-2 and kind=='playsnd' and set(fields)-common=={'value'}:
                voice=re.fullmatch(r'[sS](5000|0)\s*,\s*(0|1|2|3|99)',fields['value'])
                if voice:effect=dict(group=int(voice[1]),sample=int(voice[2]),channel=-1)
            elif quiet_attack and settle200 and kind=='afterimage' and set(fields)-common=={'time'} and fields['time']=='1':
                effect=dict(time=1)
            elif quiet_source and kind=='attackmulset' and set(fields)-common=={'value'} and fields['value']=='1':
                effect=dict(value=1)
            elif kind=='varset':
                keys=set(fields)-common
                if keys=={'v','value'}:slot,val=number(fields['v']),number(fields['value'])
                elif len(keys)==1 and re.fullmatch(r'var\([0-9]{1,2}\)',next(iter(keys))):
                    k=next(iter(keys));slot,val=int(k[4:-1]),number(fields[k])
                else:raise ValueError('unproved own variable write')
                require(0<=slot<60,'own integer slot')
                effect={'slot':slot,'value':val}
            elif kind in ('changeanim','changestate') and set(fields)-common=={'value'}:
                if re.fullmatch(r'\d{1,7}',fields['value']):effect={'value':number(fields['value'])}
            elif quiet_attack and n==attack_state and kind=='playsnd' and set(fields)-common in ({'value'},{'value','channel'}):
                snd=re.fullmatch(r'([0-9]{1,4})\s*,\s*([0-9]{1,4})',fields['value'])
                if snd and re.fullmatch(r'[0-9]{1,2}|-1',fields.get('channel','-1')):
                    effect=dict(group=int(snd[1]),sample=int(snd[2]),channel=int(fields.get('channel','-1')))
            elif normal200 and kind=='playsnd'  and (set(fields)-common=={'value','channel'} or settle200 and set(fields)-common=={'value','channel','lowpriority'} and fields['lowpriority']=='0'):
                snd=re.fullmatch(r'[sS]([0-9]{1,4})\s*,\s*([0-9]{1,4})',fields['value'])
                if settle200:
                    voice=re.fullmatch(r'[sS]([0-9]{1,4})\s*,\s*([0-9]{1,4})\s*\+\s*\(\s*random\s*%\s*([0-9]{1,2})\s*\)',fields['value'],re.I)
                    if voice and re.fullmatch(r'[0-9]{1,2}',fields['channel']):
                        effect=dict(group=int(voice[1]),sample=int(voice[2]),randomModulo=int(voice[3]),channel=int(fields['channel']))
                if snd and re.fullmatch(r'[0-9]{1,2}',fields['channel']):
                    effect=dict(group=int(snd[1]),sample=int(snd[2]),channel=int(fields['channel']))
            elif n==attack_state and kind=='changestate' and set(fields)-common=={'value','ctrl'} and fields['value']=='0' and fields['ctrl']=='1':
                effect=dict(value=0,ctrl=1)
            elif n==attack_state and kind=='hitdef':
                allowed={'attr','damage','animtype','guardflag','hitflag','priority','pausetime','sparkno','guard.sparkno','sparkxy','hitsound','guardsound','ground.type','ground.slidetime','ground.hittime','ground.velocity','airguard.velocity','air.type','air.velocity','air.hittime'}
                payload={k:v for k,v in fields.items() if k not in common}
                if attack230:allowed-={'hitflag','priority','airguard.velocity','air.type'}
                if attack201:allowed-={'hitflag','airguard.velocity','air.type'}
                require(set(payload)==allowed and payload['attr'].replace(' ','').upper()=='S,NA' and
                        all(re.fullmatch(r'[-+0-9., sSaA-Za-z]+',x) for x in payload.values()),'unproved literal normal HitDef activation')
                if attack230 or attack201:require(re.fullmatch(r'[0-9]{1,4}',payload['damage']) is not None,'unproved scalar damage')
                for key in (('pausetime',) if attack230 or attack201 else ('damage','pausetime')):
                    require(re.fullmatch(r'[0-9]{1,4}\s*,\s*[0-9]{1,4}',payload[key]) is not None,'unproved literal pair')
                for key in ('ground.slidetime','ground.hittime','air.hittime'):
                    require(re.fullmatch(r'[0-9]{1,4}',payload[key]) is not None,'unproved hit clock')
                for key in (('ground.velocity','air.velocity') if attack230 or attack201 else ('ground.velocity','air.velocity','airguard.velocity')):
                    require(re.fullmatch(r'-?(?:[0-9]+(?:\.[0-9]+)?|\.[0-9]+)(?:\s*,\s*-?(?:[0-9]+(?:\.[0-9]+)?|\.[0-9]+))?',payload[key]) is not None,'unproved literal hit velocity')
                effect=dict(payload=payload,sourcePayloadSha256=sha256(json.dumps(payload,sort_keys=True,separators=(',',':')).encode()).hexdigest())
            elif kind=='velset'  and set(fields)-common in ({'x'},{'y'},{'x','y'}):
                effect={k:number(fields[k]) for k in ('x','y') if k in fields}
                require(all(v==0 for v in effect.values()),'only exact zero authored velocity writes')
            if n==0:require(effect is not None and kind in ('changeanim','changestate','velset'),'unproved stand controller')
            controllers.append(dict(file=c['file'],line=c['line'],sha256=ir['sourceFiles'][c['file']],kind=kind,
                all=all_,groups=[groups[i] for i in sorted(groups)],effect=effect,
                persistent=int(fields.get('persistent','1')),ignoreHitPause=fields.get('ignorehitpause','0')=='1'))
        if n==attack_state:
            require([x['kind'] for x in controllers]==(['hitdef','playsnd','playsnd','changestate'] if quiet_attack else ['hitdef','changestate']) and
                    all(x['effect'] is not None for x in controllers),'unproved normal attack control body')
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
    require(quiet_source or not any(x.title in ('defaults','remap') for x in read_sections(sources[info['commandMember']])),
            'unproved command remap/default parameters')
    if quiet_source:
        for section in read_sections(sources[info['commandMember']]):
            if section.title=='remap':require(all(k==v and k in 'abcxyzs' for k,v in section.entries),'unproved quiet remap')
            if section.title=='defaults':require(dict(section.entries)=={'command.time':'15','command.buffer.time':'1'},'unproved quiet defaults')
    command_rows=[];normal_commands=[]
    for c in ir['commands']:
        d=dict(c['entries'])
        require(len(d)==len(c['entries']) and set(d)<=({'name','command','time','buffer.time'} if quiet_source else {'name','command','time'}),'unproved CMD settings')
        name=d['name'].strip('"');terms=[x.strip() for x in d['command'].split(',')]
        if quiet_source:
            require(terms and all(t and re.search(r'[FBUDabcxyzs]',t) for t in terms),'unproved empty input command')
            row=dict(name=name,file=c['file'],line=c['line'],sha256=ir['sourceFiles'][c['file']])
            if quiet_walk:
                require(all(re.fullmatch(r'[/~$]*[FBUD]{1,2}|[/~$]*[abcxyzs](?:\+[abcxyzs])*',t) for t in terms),'unproved horizontal CMD token')
                if any(re.search(r'[abcxyzs]',t) for t in terms):kind='button'
                elif any(re.search(r'[UD]',t) for t in terms):kind='vertical'
                elif terms==['/$F'] and name=='holdfwd' and d.get('time')=='1':kind='hold-forward'
                elif terms==['/$B'] and name=='holdback' and d.get('time')=='1':kind='hold-back'
                elif terms==['F','F'] and name=='FF' and d.get('time')=='10':kind='double-forward'
                elif terms==['B','B'] and name=='BB' and d.get('time')=='10':kind='double-back'
                elif name in ('AI7','AI9','AI25','AI27') and len(terms)>=18 and len(set(terms))==1 and terms[0] in ('F','B') and d.get('time')=='0':kind='repeated-ai'
                else:raise ValueError('unproved quiet horizontal command')
                row.update(kind=kind,time=int(d['time']) if 'time' in d else None)
            if quiet_attack:
                if terms==[attack_button] and name==attack_button and d.get('time')=='1':xkind='edge'
                elif terms==['/$'+attack_button] and name==attack_hold and d.get('time')=='1':xkind='hold'
                elif any(re.search(r'[FBUD]',t) for t in terms):xkind='direction'
                elif any(re.search(r'[abcyzs]',t) for t in terms):xkind='other-button'
                elif name in ('AI3','AI13','AI21','AI31') and terms==['x']*19 and d.get('time')=='0':xkind='repeated-ai-x'
                else:raise ValueError('unproved quiet x command exclusion '+name)
                normal_commands.append(dict(name=name,kind=xkind))
            command_rows.append(row)
            continue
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
        if normal200:
            # Only x or hold_x can complete from a fresh all-neutral direction,
            # single-x-only history. Other button/chord/vertical/forward/back
            # definitions are retained as classified refusals.
            xkind='other'
            if terms==[attack_button] and name==attack_button:xkind='edge'
            elif terms==['/$'+attack_button] and name==attack_hold:xkind='hold'
            elif any(re.search(r'[FBUD]',t) for t in terms):xkind='direction'
            elif any(re.search('['+''.join(b for b in 'abcxyzs' if b!=attack_button)+']',t) for t in terms):xkind='other-button'
            else:raise ValueError('unproved x-only command exclusion')
            normal_commands.append(dict(name=name,kind=xkind))
            if xkind in ('edge','hold'):require(time=='1','unproved native x command window')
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
    require(1<=carrier['life']<=10000 and (carrier['power']==3000 or quiet_source and carrier['power']<=10000) and 1<=carrier['front']<=40 and 1<=carrier['back']<=40,'carrier scope')
    walk=walk_program(sources.native_common,lib,ir,require,PIN[FILE])
    require(set(walk['constants'])=={'velocity.walk.back.x','velocity.walk.fwd.x','movement.stand.friction'},'walk constants')
    result=dict(format=1,archiveSha256=provenance['zipSha256'],definitionSha256=provenance['definitionSha256'],
        charSha256=PIN['src/char.go'],compilerSha256=PIN['src/compiler.go'],bytecodeSha256=sources.native_common.guard_bytecode,
        version=info.get('mugenversion','absent'),localcoord=[320,240],airSha256=sources.native_common.air,commands=sorted(set(names)),
        states=rows,walk=walk,horizontalInput=dict(inputSha256=sources.native_common.horizontal_input_source,commands=command_rows,carrier=carrier),dependencyClosed=False,finalLinked=False)

    if quiet_source:
        require(sources.native_common.mugen_version_source is not None,'missing version source')
        result.pop('horizontalInput')
        standing=[x['program'] for x in lib['products'] if x['program']['state']==0]
        require(len(standing)==1,'unproved quiet source public 0')
        require(sum(c['kind']=='explod' and c['effect'] is not None for s in rows for c in s['controllers'])==1,'quiet effect inventory')
        require(all(not re.search(r'numexplod\s*\(\s*6000\s*\)',v,re.I) for s in ir['states'] if s['number'] in (-3,-2,-1) for c in s['controllers'] for k,v in c['entries'] if k.startswith('trigger')),'unproved effect consumer')
        for n in (6000,6001):
            aa=[x for x in ir['actions'] if x['action']==n]
            require(len(aa)==1 and aa[0]['loop_start'] is None and [f['time'] for f in aa[0]['frames']]==[2],'unproved quiet effect AIR')
        result['quietInput']=dict(scope='human-near-normal-session-v1' if quiet_near205 and session200 else 'human-normal-session-v1' if quiet_attack and session200 else 'human-stationary-near-normal-recovery-v1' if quiet_near205 else 'human-stationary-normal-recovery-v1' if quiet_attack and recover200 else 'human-stationary-normal-settlement-v1' if quiet_attack and settle200 else 'human-stationary-normal-contact-v1' if quiet_attack and contact200 else 'human-horizontal-normal-public-stand-walk-v1' if quiet_attack else 'human-horizontal-public-stand-walk-v1' if quiet_walk else 'human-empty-input-public-stand-v1',versionSourceSha256=sources.native_common.mugen_version_source,
            inputSha256=sources.native_common.horizontal_input_source,commands=command_rows,carrier=carrier,standing=standing[0],effectAir=[6000,6001])
    if normal200:
        require(field('size','xscale')==1 and field('size','yscale')==1,'unproved unit normal collision scale')
        found=[x for x in ir['actions'] if x['action']==attack_state];require(len(found)==1,'unique actual attack AIR')
        a=found[0];dur=[x['time'] for x in a['frames']]
        require(a['loop_start'] is None and len(dur)>1 and all(0<x<=3600 for x in dur) and sum(dur)<=600,'finite attack AIR')
        max_hit=0;max_hurt=0
        for n in (0,5,20,21,attack_state):
            act=[x for x in ir['actions'] if x['action']==n];require(len(act)==1,'missing relevant AIR')
            act=act[0]
            for typ in (1,2):
                boxes=collision_boxes(act,typ,normalize_edges=True)
                reach=max((max(abs(b[0]),abs(b[2])) for f in boxes for b in f),default=0)
                if typ==1:max_hit=max(max_hit,reach)
                else:max_hurt=max(max_hurt,reach)
        attack_dist=field('size','attack.dist')
        require(max_hit>0 and max_hurt>0 and max_hit+max_hurt<240 and attack_dist+carrier['front']*2<240,'unproved far whiff geometry')
        require(sum(c['kind']=='edge' for c in normal_commands)==sum(c['kind']=='hold' for c in normal_commands)==1,'unique x recognition')
        result['normalAttack']=dict(header=attack_header,durations=dur,maxAttackReach=max_hit,maxHurtReach=max_hurt,attackDistance=attack_dist,
            quietFrames=36 if quiet_attack else max([c['time'] or 15 for c in command_rows])+1,commands=normal_commands,
            animationSourceSha256=sources.native_common.held_animation_source,versionSourceSha256=sources.native_common.mugen_version_source)
        if quiet_attack:
            pins={'src/compiler_functions.go':'9a970c936abab09906305d6b81017111b52c4b05abca2dc99b7c201bf3604a96','src/sound.go':'8648f1a497f1e2795b83f740de58e204b77152fbe386629247b17178a3b75925'}
            require(ikemen_root is not None and all(sha256((ikemen_root/p).read_bytes()).hexdigest()==h for p,h in pins.items()),'native own sound default proof')
            result['normalAttack']['ownSoundProof']=pins
        if attack230 or attack201:result['normalAttack']['attackButton']=attack_button
        require(result['normalAttack']['animationSourceSha256'] is not None and result['normalAttack']['versionSourceSha256'] is not None,'native animation/version clock proof')
    if contact200:
        require(sources.native_common.collision_system_source is not None,'native collision system proof')
        require(quiet_attack and 'mugenversion' not in info or info.get('mugenversion','').lower()=='06,14,2003b','unproved legacy contact version')
        size=next(x for x in ir['otherSections'] if x['title']=='size' and x['file']==owner)
        require(dict(size['entries']).get('draw.offset','0,0').replace(' ','')=='0,0','unproved collision origin')
        actions=[]
        for n in ((0,20,21,attack_state) if session200 else (0,attack_state)):
            a=next(a for a in ir['actions'] if a['action']==n)
            require(all(f['x']==f['y']==0 and not f['flip'] for f in a['frames']),'unproved displayed source frame transform')
            actions.append(dict(action=n,durations=[f['time'] for f in a['frames']],
                attack=collision_boxes(a,1,normalize_edges=True),hurt=collision_boxes(a,2,normalize_edges=True)))
        require(not any(actions[0]['attack']) and all(actions[0]['hurt']) and all(actions[1]['hurt']),'unproved stationary collision ownership')
        geometry=dict(systemSha256=sources.native_common.collision_system_source,actions=actions)
        if session200:geometry['sessionWalk']=True
        if quiet_attack:
            require(sources.native_common.mugen_version_source is not None,'legacy missing-version proof')
            # No custom Clsn3, interpolation, scale or angle in selected AIR bodies.
            # Check raw rows, not just the two collision types in the IR.
            selected=False
            for line in air.splitlines():
                line=line.split(';',1)[0].strip()
                if line.startswith('['):
                    m=re.fullmatch(r'\[\s*begin\s+action\s+(-?\d+)\s*\]',line,re.I)
                    selected=bool(m and int(m[1]) in ((0,20,21,attack_state) if session200 else (0,attack_state)))
                elif selected and line:
                    require(re.fullmatch(r'loopstart|clsn[12](?:default)?\s*:\s*\d+|clsn[12]\s*\[\s*\d+\s*\]\s*=\s*-?\d+\s*,\s*-?\d+\s*,\s*-?\d+\s*,\s*-?\d+|(?:-?\d+\s*,\s*){4}-?\d+',line,re.I) is not None,'unproved contact AIR row')
            payload=rows[-1]['controllers'][0]['effect']['payload']
            require(payload['hitflag'].upper()=='MAF' and payload['attr'].replace(' ','').upper()=='S,NA' and re.fullmatch(r'[0-9]+\s*,\s*hit',payload['priority'],re.I) is not None,'unproved stationary hit eligibility')
            require(not any(c['kind'] in ('width','height','size','statetypeset','angleDraw','sprpriority') and c['effect'] is not None for row in rows for c in row['controllers']),'unproved effective size mutation')
        if attack201 or quiet_attack:
            ss=dict(size['entries'])
            require(len(ss)==len(size['entries']) and field('size','height')>0 and set(ss)<={'xscale','yscale','ground.back','ground.front','air.back','air.front','height','attack.dist','proj.attack.dist','proj.doscale','head.pos','mid.pos','shadowoffset','draw.offset'},'unproved standing size override')
            geometry['sizeDisjoint']=dict(charSha256=PIN['src/char.go'],front=carrier['front'],back=carrier['back'],
                height=field('size','height'),ownerSha256=carrier['sha256'])
        result['normalAttack']['contactGeometry']=geometry
    if settle200:
        from pathlib import Path
        from .common_states import compile_ground_hit
        from .source_float import bits
        root=Path(ikemen_root).resolve();const=root/'data/common.const'
        require(const.resolve().is_relative_to(root) and const.is_file() and const.stat().st_size<65536,'common constant file')
        raw=const.read_bytes()
        require(sha256(raw).hexdigest()=='bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081','native common constant digest')
        require(not any(x['title']=='constants' for x in ir['otherSections']),'unproved constant override')
        require(field('data','attack')==field('data','defence')==100,'unproved payment scale')
        data=next(x for x in ir['otherSections'] if x['title']=='data' and x['file']==owner)
        movement=next(x for x in ir['otherSections'] if x['title']=='movement' and x['file']==owner)
        pay={}
        for k in ('default.attack.lifetopowermul','default.gethit.lifetopowermul'):
            v=re.findall(r'^'+re.escape(k)+r'\s*=\s*([0-9.]+)\s*;',raw.decode(),re.I|re.M)
            require(len(v)==1,'native normal power multiplier')
            pay[k]=float(v[0])
        payload=next(s for s in rows if s['state']==attack_state)['controllers'][0]['effect']['payload']
        if attack201:
            require('hitflag' not in payload and re.fullmatch(r'[0-9]+',payload['priority']) and payload['ground.type'].lower()=='high' and payload['animtype'].lower()=='light','unproved near normal defaults')
        elif attack230:
            require('hitflag' not in payload and 'priority' not in payload and payload['ground.type'].lower()=='low' and
                payload['animtype'].lower()=='medium','unproved alternate normal defaults')
        else:
            require(payload['hitflag'].upper()=='MAF' and payload['ground.type'].lower()=='high' and
                payload['animtype'].lower()=='light' and re.fullmatch(r'[0-9]+\s*,\s*hit',payload['priority'],re.I),'unproved normal eligibility')
        require(quiet_attack or sum(c['effect'] is not None and 'randomModulo' in c['effect'] for s in rows for c in s['controllers'])==1,'source receiver voice proof')
        result['normalAttack']['settlement']=dict(constantsSha256=sha256(raw).hexdigest(),multipliers=pay,
            defence=100,attack=100,crouchFriction=bits(dict(movement['entries'])['crouch.friction'],movement,'crouch.friction'),
            standFriction=walk['constants']['movement.stand.friction'],groundHit=compile_ground_hit(sources,air,root))
    if recover200:
        result['normalAttack']['settlement']['recoveryScope']='single-ground-return-v1'
    if session200:result['normalAttack']['settlement']['sessionScope']='bounded-four-contacts-v1'
    return result
