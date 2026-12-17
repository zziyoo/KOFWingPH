"""Run isolated native pause/resume regressions against an exported package or a built Godot project."""
import argparse
import json
import os
from pathlib import Path
import subprocess

from r17q_acceptance import FILES, key, require, rows, sha, tokens

ROOT = Path(__file__).resolve().parents[2]
PAUSE = key(540, 'Escape')
RESUME = key(580, 'Escape')
PAD_ARGS = ['--sim-pad', '--sim-pad-p1', '--sim-pad-p2']


def cases():
    # Move out for only a few ticks before pause, leaving both seats space to retreat.
    yield 'held-before', PAUSE + RESUME + key(532, 'A', 597) + key(532, 'Right', 597), (-1, 1)
    # Uncommitted transitions in the menu must not be replayed as two taps, and the
    # attack used to confirm Continue must never be delivered to the controlled fighter.
    yield 'held-during-confirm', PAUSE + key(551, 'A', 553) + key(570, 'A', 597) + key(570, 'Right', 597) + key(580, 'J', 597), (-1, 1)
    yield 'released-in-menu', PAUSE + RESUME + key(532, 'A', 558) + key(540, 'Right', 562) + key(563, 'Right', 569), (0, 0)
    yield 'changed-direction', PAUSE + RESUME + key(532, 'D', 558) + key(570, 'A', 597) + key(570, 'Right', 597), (-1, 1)
    yield 'real-backdash-after-resume', PAUSE + RESUME + key(615, 'A', 617) + key(620, 'A', 625), (0, 0)
    yield 'pad-held', PAUSE + RESUME + PAD_ARGS + ['--ui-axis=532:-0.9:LeftX:0', '--ui-axis=597:0:LeftX:0',
        '--ui-pad=570:down:DpadRight:1', '--ui-pad=597:up:DpadRight:1'], (-1, 1)
    yield 'guard-after-pause', ['--training-spot=3', *PAUSE, *RESUME, *key(538, 'Comma', 539), *key(570, 'A', 597)], None
    yield 'paused-during-intro', key(260, 'Escape') + key(315, 'Escape') + key(282, 'A', 420) + key(282, 'Right', 420), None


def check_case(log, signs, name):
    flow = {r['render']: r for r in rows(log, 'FlowAudit')}
    actors = {(int(r['logic']), int(r['fighter'])): r for r in tokens(log, 'MoveAudit')}
    if name == 'paused-during-intro':
        require(flow[300]['intro'] and flow[300]['pauseVisible'] and flow[300]['logic'] == 0,
                'Did not freeze the actual opening')
        require(flow[330]['intro'] and flow[330]['paused'] and not flow[330]['pauseVisible'],
                'Exiting pause must continue the opening without giving early control')
        require('[OpeningInput] ticks=11' in log, 'Opening input priming changed')
        initial = flow[300]['x']
        first = min(frame for frame, seat in actors if seat == 0)
        require(first == 11, 'Opening lost its eleven input-only ticks')
        moved = [int(actors[first, seat]['x']) / 65536 - initial[seat] for seat in (0, 1)]
        require(moved[0] < 0 < moved[1], f'Held retreat was lost crossing the intro pause: {moved}')
        return {'firstFightLogic': first, 'displacement': moved}

    require(flow[570]['pauseVisible'] and flow[570]['paused'] and not flow[570]['intro'], 'Not paused in live battle')
    require(not flow[600]['pauseVisible'] and not flow[600]['paused'], 'Continue did not close pause')
    pause_logic = flow[570]['logic']
    require(flow[600]['logic'] > pause_logic, 'Scheduler did not resume')
    if name == 'guard-after-pause':
        frames = [actors[frame, 0] for frame in range(pause_logic, pause_logic + 12)]
        require(any(actors[frame, 1]['move'] != '-' for frame in range(pause_logic, pause_logic + 12)),
                'Opponent failed to throw a real attack')
        guard = next((r for r in frames if r['state'] == 'Blockstun'), None)
        require(guard is not None and all(row['health'] == '1000' for row in frames),
                f'Held back failed to block an actual attack; states: {[r["state"] for r in frames]}')
        return {'resumedLogicFrame': pause_logic, 'actualGuardLogicFrame': int(guard['logic'])}

    deltas = []
    for seat, sign in enumerate(signs):
        before, after = [actors[frame, seat] for frame in (pause_logic - 1, pause_logic)]
        delta = int(after['x']) - int(before['x'])
        deltas.append(delta)
        require(after['state'] == 'Standing' and after['move'] == '-',
                f'Seat {seat + 1} generated {after["state"]}/{after["move"]} on Continue')
        require((delta > 0) - (delta < 0) == sign,
                f'Seat {seat + 1} first resumed tick retreat expected {sign}, displacement {delta}')
        for frame in range(pause_logic, pause_logic + 10):
            row = actors[frame, seat]
            require(row['move'] == '-' and row['state'] not in {'BackDash', 'Running'},
                    f'Seat {seat + 1} generated {row["state"]}/{row["move"]} from menu input')
    if name == 'real-backdash-after-resume':
        require(any(row['state'] == 'BackDash' for (frame, seat), row in actors.items()
                    if frame >= flow[600]['logic'] and seat == 0), 'Real double-tap 44 did not backdash')
    return {'resumedLogicFrame': pause_logic, 'firstTickDisplacementQ16': deltas}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    executable = parser.add_mutually_exclusive_group(required=True)
    executable.add_argument('--package-dir', type=Path)
    executable.add_argument('--godot-exe', type=Path)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--only', action='append')
    parser.add_argument('--vulkan', action='store_true')
    args = parser.parse_args()
    package = args.package_dir.resolve() if args.package_dir else None
    exe = package / 'NewKOF.exe' if package else args.godot_exe.resolve()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)

    actual_profile = Path(os.environ['APPDATA']) / 'Godot/app_userdata/NewKOF'
    user_files = [actual_profile / 'settings.json', actual_profile / 'input_bindings.json']
    before = [sha(path) for path in user_files]
    fingerprint = {name: sha(package / name) for name in FILES} if package else {exe.name: sha(exe)}
    require(all(fingerprint.values()), 'Incomplete test package or executable')
    result = []
    for name, controls, signs in cases():
        if args.only and name not in args.only:
            continue
        folder = output / name
        settings = folder / 'profile/Godot/app_userdata/NewKOF'
        settings.mkdir(parents=True)
        (settings / 'settings.json').write_text('{"schemaVersion":1,"language":"zh_CN"}', encoding='utf-8')
        env = {**os.environ, 'APPDATA': str(folder / 'profile'), 'LOCALAPPDATA': str(folder / 'cache')}
        renderer = ['--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan'] if args.vulkan else ['--headless']
        log_path = folder / 'game.log'
        command = [str(exe), *renderer, '--fixed-fps', '60', '--disable-vsync',
                   '--audio-driver', 'Dummy', '--log-file', str(log_path)]
        if not package:
            command.extend(['--path', str(ROOT)])
        command.extend(['--', '--frozen-default-bindings', '--ui-auto-start=training',
                        '--training-stance=Manual', '--ui-flow-audit', '--move-audit',
                        '--ui-quit-frame=640', *controls])
        item = {'case': name}
        try:
            with (folder / 'console.log').open('wb') as console:
                proc = subprocess.run(command, cwd=package or ROOT, env=env,
                                      creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0),
                                      stdout=console, stderr=subprocess.STDOUT, timeout=120)
            log = log_path.read_text(encoding='utf-8-sig')
            require(proc.returncode == 0, f'Native run exit {proc.returncode}')
            if args.vulkan:
                require('Vulkan ' in log and 'Forward+' in log, 'Expected Windows Vulkan renderer')
            startup, marker, battle = log.partition('[MvpScreen] Battle')
            require(bool(marker), 'Did not enter the actual battle')
            errors = ('ERROR', 'SCRIPT ERROR', 'Unhandled exception')
            # Godot's headless dummy renderer sometimes reports resource initialization
            # before any battle node exists. Report it separately, never ignore a battle error.
            item['startupErrors'] = [line for line in startup.splitlines() if line.startswith(errors)]
            known_headless = {'ERROR: Parameter "t" is null.',
                              'ERROR: System.InvalidOperationException: Handle is not initialized.'}
            require(not item['startupErrors'] or not args.vulkan and set(item['startupErrors']) <= known_headless,
                    f'Unexpected startup errors: {item["startupErrors"]}')
            require(not any(line.startswith(errors) for line in battle.splitlines()), 'Native battle logged an error')
            item.update(check_case(log, signs, name), status='verified')
        except Exception as error:
            item.update(status='failed', reason=str(error))
        result.append(item)
        print(json.dumps(item), flush=True)
    require(before == [sha(path) for path in user_files], 'Real player settings changed')
    require(not package or all(digest == sha(package / name) for name, digest in fingerprint.items()), 'Package changed')
    (output / 'summary.json').write_text(json.dumps({'fingerprint': fingerprint, 'cases': result}, indent=2), encoding='utf-8')
    return 0 if result and all(item['status'] == 'verified' for item in result) else 1


if __name__ == '__main__':
    raise SystemExit(main())
