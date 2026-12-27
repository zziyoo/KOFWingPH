"""Nested, source-anchored ZSS State 40 product; no host or roster admission."""
import re
from .expressions import parse_expression
from .source_float import bits
from .state200 import collision_boxes


def instructions(lines, require, *, run_flags=False, backdash=False, guard=False, guardhit=False, normalhit=False):
    """Preserve source order and nested if/else; reject every unknown statement."""
    rows=[(n,code.partition('#')[0].strip()) for n,code in lines]
    rows=[r for r in rows if r[1]]
    if normalhit:
        joined=[]
        for n,code in rows:
            if joined and joined[-1][1].startswith('if ') and not joined[-1][1].endswith('{'):
                first,prefix=joined[-1];joined[-1]=(first,prefix+' '+code)
            else:joined.append((n,code))
        rows=joined
    def expr(raw):
        if re.fullmatch(r'\$[a-z][a-z0-9_]*',raw,re.I if guardhit else 0):
            return ['local',raw[1:].lower() if guardhit else raw[1:]]
        if normalhit:
            raw=re.sub(r'\$([a-zA-Z][a-zA-Z0-9_]*)',lambda m:'q36local_'+m[1].lower(),raw)
        def node(e):
            if normalhit and e.kind=='symbol' and e.value.startswith('q36local_'):
                require(e.value[9:] in ('lanim','nextstate'),'unproved normal hit parameter')
                return ['local',e.value[9:]]
            return [e.kind,e.value,*[node(a) for a in e.args]]
        return node(parse_expression(raw))
    def statement(i,depth):
        line,code=rows[i]
        require(depth<=8,'nested jump source exceeds scope')
        if code.startswith('if '):
            return branch(i,code,depth)
        if m:=re.fullmatch(r'sysVar\(([0-9]+)\) := (.+);',code):
            return [line,'sysvar',expr(m[1]),expr(m[2])],i+1
        if m:=re.fullmatch(r'let ([a-z][a-z0-9_]*) = (.+);',code):
            return [line,'let',m[1],expr(m[2])],i+1
        if run_flags and (m:=re.fullmatch(r'assertSpecial\{(.+)\}',code)):
            fields=[]
            for field in m[1].split(';'):
                name,sep,value=field.strip().partition(':')
                require(sep and name in ('flag','flag2') and value.strip() in ('noWalk','noAutoTurn'),'unknown run flag')
                fields.append([name,value.strip()])
            require(fields==[['flag','noWalk'],['flag2','noAutoTurn']],'unproved ordered run flags')
            return [line,'assertspecial',fields],i+1
        if backdash and (m:=re.fullmatch(r'(ctrlSet|posSet|makeDust)\{(.+)\}',code)):
            fields=[]
            for field in m[2].split(';'):
                name,sep,value=field.strip().partition(':')
                require(sep and name in ('value','y','pos','spacing'),'unknown backdash operand')
                value=value.strip()
                if name=='pos':
                    pair=value.split(',')
                    require(len(pair)==2,'unproved dust position')
                    fields.append([name,[expr(v.strip()) for v in pair]])
                else:fields.append([name,expr(value)])
            require(len({k for k,_ in fields})==len(fields),'duplicated backdash operand')
            return [line,m[1].lower(),fields],i+1
        if normalhit and (m:=re.fullmatch(r'call (IkSys_GetHitShaking|IkSys_GetHitKnockedBack)\((.+)\);',code)):
            args=expr('q36args('+m[2]+')')
            require(args[:2]==['call','q36args'] and len(args)==(3 if m[1]=='IkSys_GetHitShaking' else 4),'unproved normal hit arguments')
            return [line,'call',m[1],args[2:]],i+1
        if normalhit and (m:=re.fullmatch(r'(hitVelSet|forceFeedback|DefenceMulSet)\{(.+)\}',code)):
            fields=[]
            for field in m[2].split(';'):
                name,sep,value=field.strip().partition(':');value=value.strip()
                require(sep and name in ('x','value','time','waveform','ampl'),'unknown normal hit operand')
                if name=='waveform':
                    require(value in ('square','sinesquare'),'unproved normal hit waveform')
                    fields.append([name,value])
                elif name=='ampl':
                    args=expr('q36args('+value+')')
                    require(3<=len(args)<=5,'unproved normal hit feedback amplitude')
                    fields.append([name,args[2:]])
                else:fields.append([name,expr(value)])
            require(len({k for k,_ in fields})==len(fields),'duplicate normal hit operand')
            return [line,m[1].lower(),fields],i+1
        if guardhit and (m:=re.fullmatch(r'call (IkSys_GuardShaking|IkSys_GuardKnockedBack)\(([0-9]+)\);',code)):
            return [line,'call',m[1],expr(m[2])],i+1
        if guardhit and (m:=re.fullmatch(r'(hitVelSet|ctrlSet|forceFeedback)\{(.+)\}',code)):
            fields=[]
            for field in m[2].split(';'):
                name,sep,value=field.strip().partition(':');value=value.strip()
                require(sep and name in ('x','value','waveform','time'),'unknown guard hit operand')
                if name=='waveform':
                    require(value=='square','unproved feedback waveform');fields.append([name,value])
                else:fields.append([name,expr(value)])
            require(len({k for k,_ in fields})==len(fields),'duplicated guard hit operand')
            return [line,m[1].lower(),fields],i+1
        if guard and (m:=re.fullmatch(r'call (IkSys_HiToLoAndLoToHi|IkSys_StopGuarding)\(\);',code)):
            return [line,'call',m[1]],i+1
        if guard and (m:=re.fullmatch(r'stateTypeSet\{(.+)\}',code)):
            fields=[]
            for field in m[1].split(';'):
                name,sep,value=field.strip().partition(':')
                require(sep and name in ('statetype','physics') and value.strip() in ('S','C','A'),'unproved guard posture operand')
                fields.append([name,value.strip()])
            require(len({k for k,_ in fields})==len(fields),'duplicated guard posture operand')
            return [line,'statetypeset',fields],i+1
        if m:=re.fullmatch(r'(velSet|velMul|changeState|changeAnim)\{(.+)\}',code):
            fields=[]
            for field in m[2].split(';'):
                name,sep,value=field.strip().partition(':')
                require(sep and name in ('x','y','value','ctrl'),'unknown jump operand')
                fields.append([name,expr(value.strip())])
            require(len({k for k,_ in fields})==len(fields),'duplicated jump operand')
            return [line,m[1].lower(),fields],i+1
        require(False,'unsupported nested jump instruction at line '+str(line))
    def sequence(i,depth):
        result=[]
        while i<len(rows) and not rows[i][1].startswith('}'):
            value,i=statement(i,depth)
            result.append(value)
        return result,i
    def branch(i,code,depth):
        line=rows[i][0]
        match=re.fullmatch(r'if (.+) \{',code)
        require(match and depth<=8,'unknown nested conditional')
        yes,j=sequence(i+1,depth+1)
        require(yes and j<len(rows),'incomplete conditional')
        tail=rows[j][1];no=[]
        if tail.startswith('} else if '):
            child,j=branch(j,tail[7:],depth+1);no=[child]
        elif tail=='} else {':
            no,j=sequence(j+1,depth+1)
            require(no and j<len(rows) and rows[j][1]=='}','incomplete else branch')
            j+=1
        else:
            require(tail=='}','unknown conditional closing')
            j+=1
        return [line,'if',expr(match[1]),yes,no],j
    result,end=sequence(0,0)
    require(result and end==len(rows),'incomplete nested source program')
    return result


def program(source,library,ir,require,pin):
    require(40 in library['selected'],'local State 40 shadows the external jump start')
    rows=source.text.splitlines();begin=library['declarations']['40'];end=library['declarations']['45']
    expected='[StateDef 40; type: S; physics: S; anim: 40; ctrl: 0; sprpriority: 1; facep2: 1;]'
    require(rows[begin-1].strip()==expected,'unexpected source jump header')
    code=instructions(enumerate(rows[begin:end-1],begin+1),require)
    owner=ir['sourceInfo']['characterCnsMember']
    tables=[s for s in ir['otherSections'] if s['title']=='velocity' and s['file']==owner]
    require(len(tables)==1,'ambiguous owner velocity table')
    table=tables[0]
    def components(key,count):
        values=[v for k,v in table['entries'] if k==key]
        require(len(values)==1 and len(values[0].split(','))==count,'unproved explicit velocity '+key)
        items=[v.strip() for v in values[0].split(',')]
        # Validate every component, including unused runjump Y. No defaults.
        return [(float(v),bits(v,table,key)) for v in items]
    nx,vy=components('jump.neu',2)
    back,=components('jump.back',1)
    fwd,=components('jump.fwd',1)
    run,ry=components('runjump.fwd',2)
    require(-64<=nx[0]<=64 and -64<=back[0]<=0 and 0<=fwd[0]<=64 and 0<=run[0]<=64 and
            -64<=vy[0]<0 and -64<=ry[0]<0,'unproved source jump velocity bounds')
    constants={f'velocity.jump.{name}':value[1] for name,value in [('neu.x',nx),('back.x',back),('fwd.x',fwd),('y',vy)]}
    constants['velocity.runjump.fwd.x']=run[1]
    actions=[a for a in ir['actions'] if a['action']==40]
    require(len(actions)==1 and actions[0]['loop_start'] is None and
            not any(collision_boxes(actions[0],1,normalize_edges=True)),'jump requires unique finite nonattacking AIR 40')
    durations=[f['time'] for f in actions[0]['frames']]
    require(durations and min(durations)>0 and sum(durations)<=30,'unproved finite AIR 40 clock')
    return dict(format=1,sourceSha256=pin,line=begin,state=40,stateType='S',physics='S',
                animation=40,control=False,spritePriority=1,faceP2=True,
                durations=durations,constants=constants,instructions=code)
