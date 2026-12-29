"""F59C4: compose complete original banks and winner source, never mutate generated output."""
from pathlib import Path
import argparse,json,os,re,subprocess,sys,zipfile
from component_acceptance import ROOT
from root_palette_bootstrap_acceptance import generate as bank_zip
from winner_outro_acceptance import split_original_root_cmd

def build(out,variant='active',base=None):
    out=Path(out);out.mkdir(parents=True,exist_ok=False)
    if base is None:
        base=out/'original-bank';bank_zip(base,'input-preintro-config-global-bars-retained-count-screen-wide')
    base=Path(base); fix=ROOT/'tests/fixtures/r19-f31'
    cns,cmd=split_original_root_cmd((fix/'winner.cns').read_text())
    cns=cns.replace('finishKinds=Knockout','finishKinds=Knockout,TimeOver').replace('command="hold pose choice"','button=A\ninput=Hold')
    # The legacy fixture also has a random fallback. Use two deterministic physical selector
    # rows in this original edition so KO and TIME OVER take precisely the same default pose.
    cns=cns.replace('randomModulo=4\nrandomEquals=0\n','')
    if variant=='long':
        cns='[NewKOF.RoundExit.v1]\nnominalTicks=225\nmaximumTicks=280\nfadeTicks=4\nskipAfterTicks=-1\n'+cns.replace('time=12','time=212')
    # WINtime is the official winner's time-over predicate, not a counter. Time is only the
    # selected root state's elapsed clock. The artificial source uses different states/slots.
    text='[State -2, my actual winner root]'+chr(10)+'type=VarSet\ntrigger1=WinTime\ntrigger1=Time=[2,4]\nv=25\nvalue=1\n'
    if variant=='long':text=text.replace('[2,4]','[100,189]')
    if variant=='multi':
        text+='\n'+text.replace('[2,4]','[6,7]')
    if variant=='wrong-test':text=text.replace('WinTime','WinKO')
    if variant=='wrong-clock':text=text.replace('Time=[2,4]','GameTime=[2,4]')
    if variant=='wrong-slot':text=text.replace('v=25','v=29')
    if variant=='wrong-range':text=text.replace('[2,4]','[4,2]')
    if variant=='unbound':text=text.replace('[2,4]','[2,3690]')
    if variant=='unsupported-clock':text+='ignorehitpause=1\n'
    if variant not in ('control','shadow','missing-return','extra-return','misplaced'):
        cns=cns.replace('[State 740, default locked branch]',text+'\n[State 740, default locked branch]')
    if variant=='postsite':
        cns=cns.replace(text+'\n','').replace('[Statedef 741]',text+'\n[Statedef 741]')
    if variant=='shadow':cns+='\n[Statedef 0]\ntype=S\nmovetype=I\nphysics=S\n'
    if variant=='extra-return':cns+='\n[Statedef 790]\ntype=S\nmovetype=I\nphysics=N\n[State 790, external return]\ntype=ChangeState\ntrigger1=Time=0\nvalue=0\nctrl=1\n'
    archive=out/'authored.zip'
    with zipfile.ZipFile(base/'owned.zip') as z,zipfile.ZipFile(archive,'w',compression=zipfile.ZIP_DEFLATED) as zd:
        for name in z.namelist():
            data=z.read(name)
            if name.endswith('.def'):data+=b'\nst=winner.cns\n'
            elif name.endswith('lantern.cns'):
                data+=b'\n'+cmd.encode()
                if variant=='misplaced':
                    mark=b'[Statedef 17]\ntype=S\nphysics=S\nsprpriority=0\n'
                    assert data.count(mark)==1
                    data=data.replace(mark,mark+text.encode()+b'\n')
                if variant=='short-effect':
                    data=data.replace(b'anim=3392\npostype=left',b'anim=3392\nremovetime=1\npostype=left')
                if variant=='cross-seat':
                    data=re.sub(rb'(?m)^(value=|\[Statedef |\[State )17(?=[\],\r\n]|$)',rb'\g<1>27',data)
                if variant=='renumbered':
                    data=re.sub(rb'(?i)(var\(|^v\s*=\s*)25(?!\d)',rb'\g<1>26',data,flags=re.M)
            elif name.endswith('.air'):data+=b'\n'+(fix/'winner.air').read_bytes()
            zd.writestr(name,data)
        if variant=='cross-seat':cns=cns.replace('740','17')
        if variant=='renumbered':
            cns=cns.replace('740','753').replace('v=25','v=26')
        zd.writestr('Neutral/winner.cns',cns)
    dom=json.loads((base/'domain.json').read_text())
    if variant=='cross-seat':dom.update(rootNeutralState=27,nativeTerminals={'27':'Standing'})
    if variant=='renumbered':dom['rootIntegerSlots']=[26 if s==25 else s for s in dom['rootIntegerSlots']]
    if variant!='missing-return':dom['winnerReturnTerminal']={'0':'Standing'}
    (out/'domain.json').write_text(json.dumps(dom))
    dest=out/'generated'
    cp=subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(out/'domain.json'),'--policy',str(base/'bank/clock/base/policy.json'),
        '--fighter-id','ReturnPilot','--visual-id','visual','--load-resources','--act-selection','1','--output',str(dest)],
        cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    report=dest/'import-report.json'
    if not report.exists():raise RuntimeError(cp.stdout+cp.stderr)
    return dest,json.loads(report.read_text())
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--variant',default='active');p.add_argument('--base',type=Path)
    a=p.parse_args();dest,r=build(a.out,a.variant,a.base);print('linked',r.get('installedInFighter'),'gaps',[(d.get('field'),d.get('reason')) for d in r['gaps'][:15]],flush=True)
