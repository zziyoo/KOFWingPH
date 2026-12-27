"""Original native ordered branch predicates against actual immutable opposite-root identities."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from native_opening_branches_acceptance import generate as branches
from component_acceptance import ROOT

def generate(out,case='amber'):
    actor='cobalt' if case=='cobalt' else 'amber'
    branches(out/'base',actor)
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text());n=domain['nativeOpeningState']
    if case!='unasserted':domain['nativeOpeningBranchIdentity']=True
    if case=='missing-provider':domain['sourceObjects'].pop('rootIdentityPredicates')
    first='Enemy(0), AuthorName = "bLuE wOrKsHoP"' if actor=='cobalt' else 'P2Name = "cObAlT pRiSm"'
    if case=='mismatch':first='P2Name = "Another Original Peer"'
    if case=='other-index':first='Enemy(1), Name = "cObAlT pRiSm"'
    if case=='enemynear':first='EnemyNear, Name = "cObAlT pRiSm"'
    if case=='unquoted':first='P2Name = S'
    if case=='wrong-selector':first='P2AuthorName = "Red Workshop"'
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as dst:
        for member in src.namelist():
            data=src.read(member)
            if member=='Neutral/lantern.cns':
                text=data.decode();mark=f'[State {n}, first acceptable authored branch]\ntype=ChangeState'
                assert text.count(mark)==1;text=text.replace(mark,mark+'\ntriggerall='+first)
                mark=f'[State {n}, overlapping second branch]\ntype=ChangeState'
                assert text.count(mark)==1;text=text.replace(mark,mark+'\ntriggerall=enemy, Name != "No Actual Peer"')
                data=text.encode()
            dst.writestr(member,data)
    dp=out/'domain.json';dp.write_text(json.dumps(domain));fid='NativeIdentityBranchCobalt' if actor=='cobalt' else 'NativeIdentityBranchAmber'
    policies=[p for p in home.rglob('policy.json') if p.parent.name=='prelude'];assert len(policies)==1
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(policies[0]),'--fighter-id',fid,'--visual-id',fid.lower(),
        '--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
