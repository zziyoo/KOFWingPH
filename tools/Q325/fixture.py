"""Private synthetic position-order fixture, made from the user's authorized source.
Never publish the fixture archive or its generated products."""
import sys,zipfile,re
src,out=sys.argv[1:3]
def add(text,state,body):
    pattern=rb'(?mi)^\s*\[statedef\s+'+str(state).encode()+rb'\][^\r\n]*'
    match=re.search(pattern,text)
    if not match: raise ValueError('missing state')
    return text[:match.end()]+b'\n'+body.encode()+b'\n'+text[match.end():]
with zipfile.ZipFile(src) as z,zipfile.ZipFile(out,'w',compression=zipfile.ZIP_DEFLATED) as target:
    for entry in z.infolist():
        data=z.read(entry)
        if entry.filename=='Krizalid/krizalid_N0.cns':
            data=add(data,-3,"[State -3,Q325]\ntype=PosSet\ntrigger1=stateno=0\nx=-70*facing\ny=0")
            data=add(data,-2,"[State -2,Q325]\ntype=PosAdd\ntrigger1=stateno=0\nx=3.25\n[State -2,Q325b]\ntype=VarSet\ntrigger1=stateno=0\nv=50\nvalue=ifelse(pos x<0,-1,1)*floor(abs(pos x))")
        if entry.filename=='Krizalid/krizalid_N.cmd':
            data=add(data,-1,"[State -1,Q325]\ntype=PosAdd\ntrigger1=stateno=0\ntrigger1=abs(pos x)=66.75\nx=2")
        target.writestr(entry,data)
