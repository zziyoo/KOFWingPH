"""Negative: a real borrowed receiver cannot execute its own authored -1."""
from pathlib import Path
from zipfile import ZipFile
import json,runpy,sys
M=runpy.run_path(str(Path(__file__).with_name('observe_native.py')))
root,products,resume=map(Path,sys.argv[1:4])
roles=json.loads((root/'roles-full.json').read_text())
with ZipFile(resume) as z:
    source=z.read('evidence/native/0-40-0.log').splitlines()
    tapelines=z.read('evidence/native/0-40-0.tape').decode().splitlines()
def decode(line):return dict(w.decode('ascii').split('=',1) for w in line.split()[2:])
native=[(int(l.split()[1]),decode(l)) for l in source if l.startswith(b'Q80 ')]
start=next(t for t,r in native if r['D'].startswith('1420/') and r['owners'].split('/')[2]=='false')
press=start+1
x,y=tapelines[press].split()
assert int(y)==0
tapelines[press]=x+' 16'
tape=root/'borrowed-receiver.tape';tape.write_text('\n'.join(tapelines)+'\n')
expected,_=M['run'](root,'kyo','rugal',0,40,tape,'borrowed-receiver')
cmd=root/roles['rugal']['cmd'];before=cmd.read_bytes()
bank=json.loads((products/(roles['rugal']['archive']+'.bank.json')).read_bytes())
sel=json.loads((products/(roles['rugal']['archive']+'.selection.json')).read_bytes())
names=list(dict.fromkeys(c['name'] for c in bank['commands']))
try:
    cmd.write_bytes(M['observe_copy'](before,names,M['fact_requests'](sel)))
    actual,raw=M['run'](root,'kyo','rugal',0,40,tape,'borrowed-receiver',True)
finally:cmd.write_bytes(before)
assert expected==actual
obs=0;found=False;recovered=False;prior=None
for line in raw.split(b'\n'):
    if line.startswith(b'Q293 PRE '):obs+=1
    elif line.startswith(b'Q80 '):
        tick=int(line.split()[1]);f=decode(line)
        if tick==press:
            assert prior and prior['owners'].split('/')[2]=='false'
            assert f['input'].split('/')[1]=='16' and f['owners'].split('/')[2]=='false'
            assert obs==0
            found=True
        if tick>press and f['owners'].split('/')[2]=='true' and obs>0:recovered=True
        obs=0;prior=f
assert found and recovered
print('native borrowed receiver accepted physical button at',press,'but its own -1 did not run; own-state return resumed observation')
