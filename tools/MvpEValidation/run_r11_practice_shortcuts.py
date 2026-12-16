"""Actual exported-package shortcut and training menu checks using saved keys."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--run-id', required=True)
    parser.add_argument('--bindings', required=True, type=Path)
    options = parser.parse_args()
    bindings = json.loads(options.bindings.read_text(encoding='utf-8-sig'))
    files = ('NewKOF.exe', 'NewKOF.pck', 'data_NewKOF_windows_x86_64/NewKOF.dll',
             'data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll')
    def fingerprint():
        return {p: hashlib.sha256((ROOT/'build/windows-mvp-e'/p).read_bytes()).hexdigest() for p in files}
    locked = fingerprint()
    results = []
    for name in ('p1-shortcuts', 'p2-shortcuts', 'training-cycles', 'training-reset', 'bindings'):
        log = ROOT/f'local-mugen/r11-{options.run_id}-{name}.log'
        if log.exists(): raise FileExistsError(log)
        folder = ROOT/f'docs/mvp-e/e5/r11/{options.run_id}/{name}'
        folder.mkdir(parents=True, exist_ok=True)
        args = [str(ROOT/'build/windows-mvp-e/NewKOF.exe'), '--fixed-fps', '60', '--log-file', str(log)]
        if name == 'bindings': args += ['--headless', '--', '--bindings-selftest']
        else:
            args += ['--', '--ui-auto-start='+('pvp' if name.endswith('shortcuts') else 'training'),
                     '--ui-initial-window=1280x720', '--power=3000', f'--ui-shot-dir={folder}',
                     '--ui-quit-frame=1500', '--move-audit', '--power-audit', '--ui-shot-logic=105,205,310']
            if name.endswith('shortcuts'):
                seat = int(name[1])-1
                for first, last, action in ((98,106,'Right' if seat==0 else 'Left'),
                        (100,105,'Avoid'), (200,205,'Blowback'), (300,305,'MaxActivate')):
                    key = bindings[f'p{seat+1}'][action][0]
                    args += [f'--ui-logic-key={first}:down:{key}', f'--ui-logic-key={last}:up:{key}']
            elif name == 'training-cycles': args.append('--ui-training-cycles=3')
            else: args.append('--ui-training-reset')
        log.with_suffix('.args.json').write_text(json.dumps({'package':locked,'arguments':args},indent=2)+'\n',encoding='utf-8')
        code = subprocess.run(args,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode
        text = log.read_text(encoding='utf-8-sig')
        result = {'case':name,'status':'verified','package':locked,
                  'log_sha256':hashlib.sha256(log.read_bytes()).hexdigest()}
        try:
            assert code==0 and locked==fingerprint()
            if name=='bindings':
                assert len(re.findall(r'\[BindingsSelfTest\] PASS',text))==14,text[-3000:]
                assert '[BindingsSelfTest] FAIL' not in text
            else:
                assert 'Vulkan ' in text
                if name.endswith('shortcuts'):
                    rows=[dict(re.findall(r'(\w+)=([^ ]*)',line)) for line in text.splitlines()
                          if line.startswith('[MoveAudit]') and f'fighter={seat} ' in line]
                    moves={r['move'] for r in rows}
                    assert {'TerryDodgeForward700','TerryGroundBlowback250','TerryMaxActivate750'}<=moves,moves
                    result['moves']=sorted(moves)
                elif name=='training-cycles':
                    cycles=re.findall(r'\[MvpCycle\] cycle=(\d+) entry=\d+ now=\d+ running=True',text)
                    assert cycles==['1','2','3'],cycles
                    result['running_cycles']=cycles
                else:
                    assert '[MvpReset] done failures=0' in text
                    assert re.search(r'\[MvpReset\].*running=True',text)
        except AssertionError as error:result.update(status='FAILED',reason=str(error))
        results.append(result)
        (ROOT/f'docs/mvp-e/e5/r11/{options.run_id}-results.json').write_text(json.dumps(results,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
        print(name,result['status'],result.get('reason',''),flush=True)
    if any(r['status']!='verified' for r in results):raise SystemExit(1)


if __name__=='__main__':main()
