"""Generate synthetic clock edge fixtures, never a source-role certificate."""
from argparse import ArgumentParser
from pathlib import Path
import json,sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.command_bank import compile_steps,INPUT_PIN,COMPILER_PIN,ENGINE

def write(out):
    if out.exists() or out.resolve().is_relative_to(ROOT):raise ValueError('fresh private test directory required')
    out.mkdir(parents=True)
    raw=['L,L','R,R','$DR','~$DR','$UL','~$UL','~DR','N','$N','~N','~30$N','~30$DR','~20L,R,x',
         '/$a+b','F,y+a,F','F,>D,DF,x','~5a,b','/5x','DB,DF,UF,a','D,DF,F,y','D,DF,F,x','D,DF,F,x','']
    rows=[]
    for i,text in enumerate(raw):
        steps,order=compile_steps(text,{'x':'a'},True,True)
        buf=1 if steps and all(k['held'] for s in steps for k in s['keys']) else 3
        rows.append(dict(name='alias' if i in (19,20,21) else f'test{i}',line=i+1,origin='synthetic',raw=text,time=20,stepTime=10,
            autoGreater=True,rawBuffer=3,buffer=buf,hitpause=i%2==0,pauseEnd=i%3==0,shared=i%2==0,steps=steps,order=order))
    data=dict(schema='source-command-bank-v1',engine=ENGINE,inputSource=INPUT_PIN,compilerSource=COMPILER_PIN,archive='0'*64,
        commandSource='1'*64,legacy=True,remap={'x':'a'},commands=rows,commonSource=None,scope='synthetic edge test only')
    (out/'edges.json').write_text(json.dumps(data,sort_keys=True,separators=(',',':')))
if __name__=='__main__':
    p=ArgumentParser(description=__doc__);p.add_argument('--out',type=Path,required=True);write(p.parse_args().out)
