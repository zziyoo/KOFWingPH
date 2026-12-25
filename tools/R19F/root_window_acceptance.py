"""Owned record of true implicit root ranges, not an implementation of an original fighter's intro."""
import json,os,re,subprocess,sys,zipfile
from pathlib import Path
from root_entry_acceptance import generate as entry
from component_acceptance import ROOT

def generate(out,case='full'):
    out.mkdir(parents=True)
    base=entry(out/'prelude').parent
    domain=json.loads((base/'domain.json').read_text())
    domain['rootIntegerSlots']=list(range(60))
    domain['rootFloatSlots']=list(range(60)) if case!='sparse' else [18,19,40,59]
    archive=out/'own.zip'
    with zipfile.ZipFile(base/'original.zip') as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for member in old.namelist():
            b=old.read(member)
            if member=='Neutral/lantern.cns':
                t=b.decode().replace('intpersistindex=31','intpersistindex=9').replace('floatpersistindex=19','floatpersistindex=30')
                # This authored variant uses literal source x=9 instead of an action-local scratch.
                t=t.replace('[State 410, source offset bank]\ntype=VarSet\ntrigger1=time=0\nvar(4)=9\n','').replace('pos=var(4),','pos=9,')
                w=''.join(f'[State -2, owned slot {i}]\ntype=VarSet\ntrigger1=1\nfvar({i})={i}\n' for i in ([29,30,40,59] if case!='sparse' else [40,59]))
                w+='[State -2, observe actual upper persistent value]\ntype=VarSet\ntrigger1=fvar(59)=59\nvar(23)=7\n'
                t=t.replace('[Statedef -1]',w+'[Statedef -1]')
                a=t.index('[State 5900, round-one');z=t.index('[State 5900, return',a)
                ops='[State 5900, default own integer range]\ntype=VarRangeSet\ntrigger1=RoundsExisted=0\nvalue=0\n'
                if case!='sparse':ops+='[State 5900, default own float range]\ntype=VarRangeSet\ntrigger1=RoundsExisted=0\nfvalue=0\n'
                t=t[:a]+ops+t[z:]
                reads={'nonascii-high':'５９','nonascii-low':'٢٩','unknown-high':'60'}
                if case in reads:t=t.replace('trigger1=fvar(59)=59','trigger1=fvar('+reads[case]+')=59')
                if case=='integer-unicode-dest':t=t.replace('var(23)=7','var(２３)=7')
                if case=='indexed-unicode-dest':t=t.replace('var(23)=7','v=٢٣\nvalue=7')
                if case=='unicode-predicate':t=t.replace('trigger1=fvar(59)=59','trigger1=fvar(59)=５９')
                if case=='unicode-value':t=t.replace('var(23)=7','var(23)=７')
                if case=='raw-alias':t=t.replace('[Statedef -1]','[State -2, noncanonical root writer]\ntype=VarSet\ntrigger1=1\nfvar(059)=12\n[Statedef -1]')
                b=t.encode()
            new.writestr(member,b)
    dp=out/'domain.json';dp.write_text(json.dumps(domain));dest=out/'generated'
    proc=subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def','--source-domain',str(dp),'--policy',str(base/'policy.json'),'--fighter-id','OwnSparse','--visual-id','owned-window','--load-resources','--output',str(dest)],cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if proc.returncode:raise ValueError(proc.stderr or proc.stdout)
    return dest

if __name__=='__main__': print(generate(Path(sys.argv[1]),*sys.argv[2:]))
