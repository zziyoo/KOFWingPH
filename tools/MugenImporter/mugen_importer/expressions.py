"""Bounded, inert CNS expression trees. No Python source evaluation or scripts.

The evaluator is a pure offline subset. Assignment and redirects are preserved
for dependency analysis, but deliberately cannot execute here.
"""
from dataclasses import dataclass
from fractions import Fraction
import re
import struct
import math


class ExpressionError(ValueError):
    pass


@dataclass(frozen=True)
class Expr:
    kind: str
    value: str = ''
    args: tuple = ()

    def document(self):
        return {'kind': self.kind, 'value': self.value,
                'args': [a.document() for a in self.args]}

    def walk(self):
        yield self
        for child in self.args:
            yield from child.walk()


_TOKEN = re.compile(r'\s*("[^"\r\n]*"|(?:\d+(?:\.\d*)?|\.\d+)|[A-Za-z_][\w.]*|:=|!=|<=|>=|&&|\|\||\^\^|\*\*|[+*/%!=<>~&|^(),\[\]-])')
_PREC = {'||':1,'^^':2,'&&':3,'|':4,'^':5,'&':6,':=':7,
         '=':8,'!=':8,'<':9,'>':9,'<=':9,'>=':9,
         '+':10,'-':10,'*':11,'/':11,'%':11,'**':12}


def parse_expression(text):
    if not text.strip() or len(text)>2048:
        raise ExpressionError('expression length outside budget')
    tokens=[];pos=0
    while pos<len(text.rstrip()):
        match=_TOKEN.match(text,pos)
        if not match:raise ExpressionError(f'unrecognized expression at offset {pos}')
        tokens.append(match[1]);pos=match.end()
        if len(tokens)>256:raise ExpressionError('expression token budget exceeded')
    index=0;nodes=0

    def make(kind,value='',args=()):
        nonlocal nodes
        nodes+=1
        if nodes>256:raise ExpressionError('expression node budget exceeded')
        return Expr(kind,value,tuple(args))

    def take(want=None):
        nonlocal index
        if index>=len(tokens):raise ExpressionError('unexpected end of expression')
        token=tokens[index]
        if want is not None and token!=want:raise ExpressionError(f'expected {want}, got {token}')
        index+=1
        return token

    def peek():return tokens[index] if index<len(tokens) else ''

    def is_range():
        if peek()=='[':return True
        if peek()!='(':return False
        depth=0
        for token in tokens[index+1:]:
            if token in ('(', '['):depth+=1
            elif token in (')',']'):
                if depth==0:return False
                depth-=1
            elif token==',' and depth==0:return True
        return False

    def parse(minimum=0,depth=0):
        if depth>32:raise ExpressionError('expression nesting budget exceeded')
        token=take()
        if token in ('!','~','+','-'):
            left=make('unary',token,[parse(13,depth+1)])
        elif token=='(':
            left=parse(0,depth+1);take(')')
        elif token.startswith('"'):left=make('string',token[1:-1])
        elif re.fullmatch(r'\d+(?:\.\d*)?|\.\d+',token):left=make('number',token)
        elif re.fullmatch(r'[A-Za-z_][\w.]*',token):
            name=token.lower()
            if name in ('vel','pos','p2bodydist','p2dist','screenpos','hitvel') and peek().lower() in ('x','y'):
                name+=' '+take().lower()
            if name=='animelem' and peek()=='=':
                take();element=take()
                if not element.isdigit():raise ExpressionError('legacy AnimElem requires an integer literal')
                comparison='=';offset='0'
                if peek()==',':
                    take();comparison=take()
                    if comparison not in ('=','!=','<','>','<=','>='):raise ExpressionError('invalid AnimElem clock comparison')
                    sign=take() if peek() in ('+','-') else ''
                    offset=sign+take()
                    if not re.fullmatch(r'[+-]?\d+',offset):raise ExpressionError('legacy AnimElem requires an integer clock literal')
                left=make('legacy-animelem',comparison,[make('number',element),make('number',offset)])
            elif peek()=='(':
                take();args=[]
                if peek()!=')':
                    args.append(parse(0,depth+1))
                    while peek()==',':take();args.append(parse(0,depth+1))
                take(')');left=make('call',name,args)
            elif name in ('s','c','a','l','i','h','n'):left=make('string',name.upper())
            else:left=make('symbol',name)
            if name in ('root','parent','helper','target','partner','enemy','enemynear','playerid') and peek()==',':
                take();left=make('redirect','',[left,parse(13,depth+1)])
        else:raise ExpressionError('unexpected expression token: '+token)
        while peek() in _PREC and _PREC[peek()]>=minimum:
            op=take();priority=_PREC[op]
            if op in ('=','!=') and is_range():
                opening=take();lower=parse(0,depth+1);take(',');upper=parse(0,depth+1);closing=take()
                if closing not in (')',']'):raise ExpressionError('invalid interval terminator')
                left=make('interval',op+opening+closing,[left,lower,upper])
            else:
                right=parse(priority+(op!=':='),depth+1)
                left=make('assign' if op==':=' else 'binary',op,[left,right])
        return left

    result=parse()
    # Comma at the outer level is a source redirect, not a Python tuple.
    if peek()==',':
        take();result=make('redirect','',[result,parse()])
    if index!=len(tokens):raise ExpressionError('unconsumed expression token: '+peek())
    return result


def evaluate(expr, context, *, modern_power=False):
    context={key.lower():value for key,value in context.items()}
    def bounded(v):
        if isinstance(v,(int,Fraction)):
            if abs(v.numerator)>2**53 or v.denominator>2**149:
                raise ExpressionError('value outside rational budget')
            if isinstance(v,int) and not -(2**31)<=v<2**31:
                raise ExpressionError('source integer overflow requires explicit handling')
        return v

    def source_float(v):
        value=struct.unpack('<f',struct.pack('<f',float(v)))[0]
        if not math.isfinite(value):raise ExpressionError('nonfinite source float')
        return bounded(Fraction(value))

    def visit(n):
        if n.kind=='number':return source_float(n.value) if '.' in n.value else bounded(int(n.value))
        if n.kind=='string':return n.value
        if n.kind=='legacy-animelem':
            key=f'animelemtime({visit(n.args[0])})'
            if key not in context:raise ExpressionError('unresolved animation clock: '+key)
            a=context[key];b=visit(n.args[1])
            return int({'=':lambda:a==b,'!=':lambda:a!=b,'<':lambda:a<b,'>':lambda:a>b,
                        '<=':lambda:a<=b,'>=':lambda:a>=b}[n.value]())
        if n.kind=='symbol':
            if n.value not in context:raise ExpressionError('unresolved symbol: '+n.value)
            return bounded(context[n.value])
        if n.kind=='unary':
            if n.value=='-' and n.args[0]==Expr('number','2147483648'):return -(2**31)
            a=visit(n.args[0])
            if isinstance(a,str):raise ExpressionError('numeric unary operand required')
            if n.value=='!':return int(not a)
            if n.value=='~':
                if not isinstance(a,int):raise ExpressionError('integer bitwise operand required')
                return bounded(~int(a))
            return bounded(a if n.value=='+' else -a)
        if n.kind=='call':
            name=n.value
            if name=='cond' and len(n.args)==3:return visit(n.args[1] if visit(n.args[0]) else n.args[2])
            args=[visit(a) for a in n.args]
            if name=='ifelse' and len(args)==3:return args[1] if args[0] else args[2]
            if name in ('floor','ceil','abs') and len(args)==1:
                if name=='abs':return bounded(abs(args[0]))
                a=Fraction(args[0]);return bounded(a.numerator//a.denominator if name=='floor' else -(-a.numerator//a.denominator) if name=='ceil' else abs(a))
            if name in ('var','fvar','animelemtime','const','selfanimexist') and len(args)==1:
                key=f'{name}({args[0]})'.lower()
                if key in context:return source_float(context[key]) if name=='fvar' else bounded(context[key])
            raise ExpressionError('unresolved function: '+name)
        if n.kind=='interval':
            a,lo,hi=[visit(x) for x in n.args];op=n.value
            if any(isinstance(v,Fraction) for v in (a,lo,hi)):
                a,lo,hi=[source_float(v) for v in (a,lo,hi)]
            inside=(a>=lo if op[-2]=='[' else a>lo) and (a<=hi if op[-1]==']' else a<hi)
            return int(inside if op.startswith('=') else not inside)
        if n.kind=='group':
            if n.value=='&&':return int(all(visit(a) for a in n.args))
            return int(any(visit(a) for a in n.args))
        if n.kind=='binary':
            op=n.value;a=visit(n.args[0])
            b=visit(n.args[1])
            if isinstance(a,(int,Fraction)) and isinstance(b,(int,Fraction)) and (isinstance(a,Fraction) or isinstance(b,Fraction)):
                a,b=source_float(a),source_float(b)
            if op in ('=','!=','<','>','<=','>='):
                return int({'=':lambda:a==b,'!=':lambda:a!=b,'<':lambda:a<b,'>':lambda:a>b,
                                 '<=':lambda:a<=b,'>=':lambda:a>=b}[op]())
            if op in ('&&','||','^^'):
                return int(bool(a) and bool(b) if op=='&&' else bool(a) or bool(b) if op=='||' else bool(a)!=bool(b))
            if isinstance(a,str) or isinstance(b,str):raise ExpressionError('numeric binary operands required')
            if op in ('&','|','^','%'):
                if not isinstance(a,int) or not isinstance(b,int):raise ExpressionError('integer operands required')
                x,y=int(a),int(b)
                if op=='%':return bounded(x-int(Fraction(x,y))*y)
                return bounded({'&':lambda:x&y,'|':lambda:x|y,'^':lambda:x^y}[op]())
            if op=='**':
                if b.denominator!=1 or abs(b)>16:raise ExpressionError('exponent budget exceeded')
                value=Fraction(a)**int(b)
                return bounded(int(value)) if isinstance(a,int) and isinstance(b,int) and (a>=0 or modern_power) and b>=0 else source_float(value)
            if op=='/' and isinstance(a,int) and isinstance(b,int):return bounded(int(Fraction(a,b)))
            value={'+':lambda:a+b,'-':lambda:a-b,'*':lambda:a*b,'/':lambda:a/b}[op]()
            return bounded(value) if isinstance(a,int) and isinstance(b,int) else source_float(value)
        raise ExpressionError('unsupported expression node: '+n.kind)
    try:return visit(expr)
    except (ZeroDivisionError,TypeError,KeyError,OverflowError) as e:raise ExpressionError(str(e)) from e


def trigger_expression(entries):
    if sum(key.startswith('trigger') for key,_ in entries)>128:
        raise ExpressionError('controller trigger budget exceeded')
    groups={};all_=[]
    for key,value in entries:
        if key=='triggerall':all_.append(parse_expression(value))
        elif re.fullmatch(r'trigger[1-9]\d*',key):groups.setdefault(int(key[7:]),[]).append(parse_expression(value))
        elif key.startswith('trigger'):raise ExpressionError('invalid trigger group: '+key)
    if not groups:raise ExpressionError('controller has no numbered trigger group')
    if sorted(groups)!=list(range(1,len(groups)+1)):
        raise ExpressionError('noncontiguous trigger groups require explicit source handling')
    def fold(op,items):
        result=items[0]
        for value in items[1:]:result=Expr('group',op,(result,value))
        return result
    return fold('&&',[*all_,fold('||',[fold('&&',values) for _,values in sorted(groups.items())])])
