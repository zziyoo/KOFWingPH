"""Narrow source-owned ChangeAnim prefix: an integer mode, and current own animation."""
import re
from .expressions import Expr,trigger_expression,ExpressionError
def parse(c):
    entries=c['entries']; values=[v for k,v in entries if k=='value']
    if c['type']!='changeanim' or len(values)!=1 or sum(k=='type' for k,_ in entries)!=1 or any(
       k not in ('type','value','triggerall','trigger1') or not v.isascii() for k,v in entries):return None
    if not re.fullmatch(r'[0-9]{1,7}',values[0]):return None
    anim=int(values[0])
    try:e=trigger_expression(entries)
    except (ValueError,ExpressionError):return None
    def flatten(e):
        if e.kind in ('binary','group') and e.value=='&&':return [n for a in e.args for n in flatten(a)]
        return [e]
    terms=flatten(e)
    def positive(n,limit):
        if n.kind=='number' and re.fullmatch(r'(?:0|[1-9][0-9]{0,6})',n.value) and int(n.value)<=limit:return int(n.value)
    slot=None; expected=None; notcurrent=False
    life=None;alive=None
    if not 2<=len(terms)<=4:return None
    for term in terms:
        if term==Expr('symbol','alive'):
            if alive is not None:return None
            alive=True;continue
        if term==Expr('unary','!',(Expr('symbol','alive'),)):
            if alive is not None:return None
            alive=False;continue
        if term.kind!='binary' or len(term.args)!=2:return None
        a,b=term.args
        if term.value=='!=' and a==Expr('symbol','anim') and positive(b,9999999)==anim:
            if notcurrent:return None
            notcurrent=True
        elif term.value=='=' and a.kind=='call' and a.value=='var' and len(a.args)==1:
            if slot is not None:return None
            slot=positive(a.args[0],59);expected=positive(b,9999999)
        elif term.value=='=' and a==Expr('symbol','life') and life is None:
            life=positive(b,9999999)
            if life is None:return None
        else:return None
    if None in (slot,expected) or not notcurrent:return None
    return dict(slot=slot,equals=expected,animation=anim,
                **({} if life is None else {'lifeEquals':life}),**({} if alive is None else {'aliveEquals':alive}))

def layouts(text):
    """Keep only the physical AIR body; a normalized parsed frame omits native visual modifiers."""
    from .source_text import source_lines
    blocks={};body=None
    for raw in source_lines(text):
        v=raw.partition(';')[0].strip()
        if not v:continue
        if v.startswith('['):
            h=re.fullmatch(r'\[\s*begin\s+action\s+([0-9]{1,9})\s*\]',v,re.I|re.ASCII)
            body=[] if h else None
            if h:blocks.setdefault(int(h[1]),[]).append(body)
        elif body is not None:body.append(v)
    return blocks

def literal_air(blocks,num,parsed):
    blocks=blocks.get(num,[])
    if len(blocks)!=1:return False
    frames=[];loop=None;pending=0;next_index=0
    for line in blocks[0]:
        if line.lower()=='loopstart':
            if loop is not None or pending:return False
            loop=len(frames);continue
        decl=re.fullmatch(r'clsn([12])(?:default)?\s*:\s*([0-9]{1,2})',line,re.I|re.ASCII)
        if decl:
            if pending or int(decl[2])>16 or decl[1]=='1' and int(decl[2])!=0:return False
            pending=int(decl[2]);next_index=0;continue
        box=re.fullmatch(r'clsn2\[\s*([0-9]{1,2})\s*\]\s*=\s*(.*)',line,re.I|re.ASCII)
        if box:
            coords=[x.strip() for x in box[2].split(',')]
            if pending<=0 or int(box[1])!=next_index or len(coords)!=4 or any(not re.fullmatch(r'-?[0-9]{1,5}',v) or abs(int(v))>32767 for v in coords):return False
            next_index+=1;pending-=1;continue
        q=[x.strip() for x in line.split(',')]
        if pending or len(q)<5 or any(q[5:]) or not all(re.fullmatch(r'-?[0-9]{1,10}',v) for v in q[:5]):return False
        g,i,x,y,t=map(int,q[:5])
        if not(0<=g<=65535 and 0<=i<=65535 and -32767<=x<=32767 and -32767<=y<=32767 and (t==-1 or 1<=t<=3600)):return False
        frames.append((g,i,x,y,t))
    return (not pending and 1<=len(frames)<=128 and len(frames)==len(parsed['frames']) and loop==parsed['loop_start']
        and (loop is None or loop<len(frames)) and all(row[-1]>0 for row in frames[:-1]) and
        frames==[tuple(f[k] for k in ('group','image','x','y','time')) for f in parsed['frames']])
