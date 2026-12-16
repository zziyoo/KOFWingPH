"""Run delivery-package gates while locking EXE, PCK and both external C# DLLs.

PCK alone cannot identify a Godot .NET build. Every step binds its command, output,
exit code and log to the full four-file fingerprint, checked again on completion.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--run-id', required=True)
    parser.add_argument('--bindings', required=True, type=Path)
    parser.add_argument('--step', action='append', choices=('geyser', 'buster', 'high-angle', 'camera', 'stages', 'matches', 'cancel', 'mirror'))
    parser.add_argument('--geyser-stance', action='append', choices=('stand', 'crouch', 'air', 'guard'))
    parser.add_argument('--high-angle-near-guard', action='store_true')
    options = parser.parse_args()
    files = ('NewKOF.exe', 'NewKOF.pck', 'data_NewKOF_windows_x86_64/NewKOF.dll',
             'data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll')
    def fingerprint():
        return {p: hashlib.sha256((ROOT/'build/windows-mvp-e'/p).read_bytes()).hexdigest() for p in files}
    locked = fingerprint()
    common = ['--bindings', str(options.bindings)]
    jobs = []
    for name, tool, extra in (
        ('geyser', 'run_r11_geyser_matrix.py', common + [item for seat in (1, 2) for button in ('A', 'C')
            for version in ('normal', 'max') for stance in (options.geyser_stance or ('stand', 'guard'))
            for item in ('--case', f'p{seat}-{button}-{version}-near-{stance}')]),
        ('buster', 'run_r11_buster_matrix.py', common),
        ('high-angle', 'run_r11_high_angle_matrix.py', common+(['--guard-only','--guard-distance','near'] if options.high_angle_near_guard else [])),
        ('camera', 'run_r11_viewports.py', []),
        ('stages', 'run_r11_stages.py', []),
        ('matches', 'run_r11_full_matches.py', common),
        ('cancel', 'run_r11_cancel_matrix.py', common),
        ('mirror', 'run_r11_mirror_keys.py', common)):
        if options.step and name not in options.step: continue
        run_id = f'{options.run_id}-{name}'
        args = [sys.executable, f'tools/MvpEValidation/{tool}', '--run-id', run_id, *extra]
        log = ROOT/f'local-mugen/r11-{run_id}-driver.log'
        if log.exists(): raise FileExistsError(log)
        jobs.append({'step': name, 'run_id': run_id, 'arguments': args, 'driver_log': str(log.relative_to(ROOT))})
    manifest = {'source_commit': subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=ROOT, text=True).strip(),
                'package': locked, 'bindings_sha256': hashlib.sha256(options.bindings.read_bytes()).hexdigest(), 'jobs': jobs}
    output = ROOT/f'docs/mvp-e/e5/r11/{options.run_id}-package-gates.json'
    if output.exists(): raise FileExistsError(output)
    def save(): output.write_text(json.dumps(manifest, indent=2)+'\n', encoding='utf-8')
    save()
    for job in jobs:
        assert locked == fingerprint(), 'Package changed before gate'
        with (ROOT/job['driver_log']).open('wb') as stream:
            job['exit_code'] = subprocess.run(job['arguments'], cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT).returncode
        job['driver_log_sha256'] = hashlib.sha256((ROOT/job['driver_log']).read_bytes()).hexdigest()
        assert locked == fingerprint(), 'Package changed during gate'
        if job['step'] == 'camera' and job['exit_code'] == 0:
            job['summary_exit_code'] = subprocess.run([sys.executable, 'tools/MvpEValidation/summarize_r11_viewports.py',
                '--run-id', job['run_id']], cwd=ROOT).returncode
        if job['step'] == 'mirror' and job['exit_code'] == 0:
            job['summary_exit_code'] = subprocess.run([sys.executable, 'tools/MvpEValidation/summarize_r11_mirror_keys.py',
                '--run-id', job['run_id'], '--helper-chip', '9'], cwd=ROOT).returncode
        save()
        print(job['step'], job['exit_code'], flush=True)
    if any(job['exit_code'] or job.get('summary_exit_code', 0) for job in jobs): raise SystemExit(1)


if __name__ == '__main__': main()
