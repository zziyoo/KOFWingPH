"""Owned original archive: ordered integer and exact-float source range writes."""
import argparse,json,os,subprocess,sys,zipfile
from pathlib import Path
from component_acceptance import ROOT,FIX,generate as base

def generate(out,*,root_rows=None,helper_rows=None,second_root_rows=None,allow_gaps=False):
    out.mkdir(parents=True,exist_ok=False);base(out/'original');archive=out/'range-owned.zip'
    def row(op,values,trig='1'):
        return f'[State 12345, range write]\ntype={op}\ntrigger1={trig}\n{values}\n'
    r=root_rows if root_rows is not None else ''.join([
        row('VarRangeSet','first=59\nlast=59\nvalue=93'),row('VarRangeSet','first=59\nlast=59\nfvalue=73'),
        row('VarRangeSet','value=0','RoundsExisted=0'),row('VarRangeSet','fvalue=0','RoundsExisted=0'),
        row('VarRangeSet','first=7\nlast=9\nvalue=13'),row('VarRangeSet','first=8\nlast=8\nfvalue=5'),
        row('VarSet','v=8\nvalue=15','var(8)=13')])
    h=helper_rows if helper_rows is not None else ''.join([
        row('VarRangeSet','fvalue=0'),row('VarRangeSet','first=59\nlast=59\nfvalue=17'),
        row('VarRangeSet','first=2\nlast=3\nvalue=21'),row('VarRangeSet','first=2\nlast=3\nfvalue=-9')])
    with zipfile.ZipFile(out/'original/lantern-pilot-owned.zip') as z,zipfile.ZipFile(archive,'x') as target:
        for name in z.namelist():
            data=z.read(name)
            if name.endswith('lantern.cns'):
                src=data.decode('utf-8')
                src=src.replace('[State 410, source offset bank]',r+'[State 410, source offset bank]')
                src=src.replace('[State 701, source acceleration]',h+'[State 701, source acceleration]')
                if second_root_rows:src=src.replace('[State 411, move during action]',second_root_rows+'[State 411, move during action]')
                data=src.encode()
            target.writestr(name,data)
    dst=out/'generated';args=[sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive.resolve()),'--def-file','lantern.def','--source-domain',str(FIX/'domain.json'),'--policy',str(FIX/'policy.json'),'--fighter-id','RangePilot','--visual-id','range-pilot','--load-resources','--output',str(dst.resolve())]
    subprocess.run(args,cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},check=True,capture_output=True,text=True)
    report=json.loads((dst/'import-report.json').read_text());
    if not allow_gaps and report['gaps']:raise AssertionError(report['gaps'])
    return dst,report

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);a=p.parse_args();print(generate(a.out)[0])
